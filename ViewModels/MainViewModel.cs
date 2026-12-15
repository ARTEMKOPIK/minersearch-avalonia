using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using MinerSearch.Avalonia.Models;
using MinerSearch.Avalonia.Services;

namespace MinerSearch.Avalonia.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly MinerSearchCoreEngine _engine = new();
    private readonly List<EngineResult> _lastResults = new();
    private readonly List<ResultVm> _effectiveResults = new();
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _scanTimer;
    private readonly Stopwatch _scanWatch = new();
    private CancellationTokenSource? _scanCts;

    private string _currentPage = "scan";
    private string _filter = "all";
    private bool _isScanRunning;
    private bool _isScanStopped;
    private bool _isReviewActive;
    private bool _hasLastScan;
    private bool _rebootDone;
    private bool _isSelectiveOpen;
    private ScanMode _mode = ScanMode.Quick;
    private double _scanProgress;
    private string _currentStageLabel = "";
    private string _currentItem = "";
    private string _elapsedText = "00:00";
    private int _processedCount;
    private double _scanDepth = 8;
    private string _folder = "";
    private bool _scanOnly;
    private bool _scanAllDrives;
    private bool _removeEmptyTasks;
    private bool _verboseLog;
    private bool _statisticsEnabled = true;
    private bool _autoAccept;
    private bool _isEnglish;
    private bool _isDarkTheme = true;
    private string _selectedBulkAction = ReviewItemVm.Placeholder;
    private bool _suppressBulk;
    private bool _suppressQuarantineSync;
    private bool _isLogModalOpen;
    private bool _isEulaModalOpen;
    private bool _isRebootModalOpen;
    private bool _isDeleteModalOpen;
    private string _deleteModalText = "";
    private readonly List<string> _pendingDeleteIds = new();
    private string _toastText = "";
    private bool _toastVisible;
    private bool _toastIsWarn;
    private int _found;
    private int _neutralized;
    private int _suspicious;
    private int _skipped;
    private DateTime? _lastScanTime;
    private string _lastScanError = "";

    // ===== Автообновление и настройки =====
    private readonly UpdateService _updateService = new();
    private readonly DispatcherTimer _updateDailyTimer;
    private AppSettings _appSettings = new();
    private UpdateInfo? _availableUpdate;
    private CancellationTokenSource? _updateCts;
    private bool _isUpdateChecking;
    private bool _isUpdateDownloading;
    private bool _isUpdateInstalling;
    private bool _isUpdateDownloaded;
    private bool _updateBannerDismissed;
    private string _downloadedUpdatePath = "";
    private double _updateProgress;
    private string _updateProgressText = "";
    private string _updateStatusText = "Проверка обновлений ещё не выполнялась";
    private string _updateStatusTone = "info";
    private DateTimeOffset? _lastUpdateCheck;
    private DateTimeOffset? _lastUpdateRequestUtc;
    private bool _autoCheckUpdates = true;
    private bool _autoInstallUpdates;
    private string _gitHubToken = "";
    private bool _startedAfterUpdate;

    public ObservableCollection<StageOptionVm> StageOptions { get; } = new();
    public ObservableCollection<StageVm> ScanStages { get; } = new();
    public ObservableCollection<LogEntryVm> LogEntries { get; } = new();
    public ObservableCollection<LogEntryVm> LogTail { get; } = new();
    public ObservableCollection<ReviewItemVm> ReviewItems { get; } = new();
    public ObservableCollection<ResultVm> Results { get; } = new();
    public ObservableCollection<QuarantineItemVm> QuarantineItems { get; } = new();
    public ObservableCollection<UpdateNoteLine> UpdateNotes { get; } = new();

    public IReadOnlyList<string> BulkActionOptions => ReviewItemVm.ActionLabels;
    public bool HasLog => LogEntries.Count > 0;

    public MainViewModel()
    {
        _appSettings = SettingsService.Load();
        _isDarkTheme = _appSettings.IsDarkTheme;
        _isEnglish = _appSettings.IsEnglish;
        _statisticsEnabled = _appSettings.StatisticsEnabled;
        _autoAccept = _appSettings.AutoAccept;
        _autoCheckUpdates = _appSettings.AutoCheckUpdates;
        _autoInstallUpdates = _appSettings.AutoInstallUpdates;
        _gitHubToken = _appSettings.GitHubToken ?? "";
        _startedAfterUpdate = Program.StartedAfterUpdate;
        if (!string.IsNullOrEmpty(_appSettings.LastUpdateCheckUtc) &&
            DateTimeOffset.TryParse(_appSettings.LastUpdateCheckUtc, out var parsedLastCheck))
            _lastUpdateCheck = parsedLastCheck;
        if (_startedAfterUpdate)
        {
            _updateStatusText = $"Обновление установлено: v{AppInfo.Version}";
            _updateStatusTone = "ok";
        }
        Palette.IsDark = _isDarkTheme;
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); IsToastVisible = false; };
        _scanTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _scanTimer.Tick += (_, _) => { if (IsScanRunning || IsScanStopped) ElapsedText = FormatElapsed(_scanWatch.Elapsed); };
        _updateDailyTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        _updateDailyTimer.Tick += (_, _) =>
        {
            if (_autoCheckUpdates && NeedsPeriodicUpdateCheck() && !_isUpdateChecking && !_isUpdateDownloading && !_isUpdateInstalling)
                _ = CheckUpdatesAsync(false);
        };
        _updateDailyTimer.Start();

        // Commands
        NavScanCommand = new RelayCommand(() => Navigate("scan"));
        NavResultsCommand = new RelayCommand(() => Navigate("results"));
        NavQuarantineCommand = new RelayCommand(() => Navigate("quarantine"));
        NavSettingsCommand = new RelayCommand(() => Navigate("settings"));
        NavAboutCommand = new RelayCommand(() => Navigate("about"));
        NavReviewCommand = new RelayCommand(() => Navigate("review"));

        SetDarkThemeCommand = new RelayCommand(() => SetTheme(true));
        SetLightThemeCommand = new RelayCommand(() => SetTheme(false));
        SetRuCommand = new RelayCommand(() => { IsEnglish = false; });
        SetEnCommand = new RelayCommand(() => { IsEnglish = true; });

        StartQuickCommand = new RelayCommand(() => _ = StartScanAsync(ScanMode.Quick));
        StartFullCommand = new RelayCommand(() => _ = StartScanAsync(ScanMode.Full));
        StartSelectiveCommand = new RelayCommand(() => _ = StartScanAsync(ScanMode.Selective), () => StageOptions.Any(s => s.IsEnabled));
        StopScanCommand = new RelayCommand(StopScan, () => IsScanRunning);
        ResetIdleCommand = new RelayCommand(ResetToIdle);
        ToggleSelectiveCommand = new RelayCommand(() => IsSelectiveOpen = !IsSelectiveOpen);

        ApplyReviewCommand = new RelayCommand(() => ApplyReview("apply"), () => CanApplyReview);
        RecommendedReviewCommand = new RelayCommand(() => ApplyReview("recommended"));
        SkipAllReviewCommand = new RelayCommand(() => ApplyReview("skipall"));

        SetFilterAllCommand = new RelayCommand(() => SetFilter("all"));
        SetFilterThreatsCommand = new RelayCommand(() => SetFilter("threats"));
        SetFilterSuspiciousCommand = new RelayCommand(() => SetFilter("suspicious"));
        SetFilterSkippedCommand = new RelayCommand(() => SetFilter("skipped"));

        OpenLogCommand = new RelayCommand(() => IsLogModalOpen = true);
        OpenEulaCommand = new RelayCommand(() => IsEulaModalOpen = true);
        LogsFolderCommand = new RelayCommand(() =>
        {
            var folder = _engine.LogsFolder;
            ShowToast(string.IsNullOrEmpty(folder) ? "Журналы проверок ещё не созданы" : $"Журналы проверок: {folder}");
        });
        GoQuarantineCommand = new RelayCommand(() => Navigate("quarantine"));
        GoScanCommand = new RelayCommand(() => Navigate("scan"));
        OpenResultsCommand = new RelayCommand(() => Navigate("results"));
        RequestRebootCommand = new RelayCommand(() => IsRebootModalOpen = true);
        ConfirmRebootCommand = new RelayCommand(ConfirmReboot);
        CloseModalCommand = new RelayCommand(CloseModals);

        ToggleQuarantineAllCommand = new RelayCommand(ToggleQuarantineAll);
        RestoreOneCommand = new RelayCommand(p => { if (p is QuarantineItemVm q) RestoreItems(new[] { q }); });
        DeleteOneCommand = new RelayCommand(p => { if (p is QuarantineItemVm q) RequestDelete(new[] { q }); });
        RestoreSelectedCommand = new RelayCommand(RestoreSelected, () => SelectedQuarantineCount > 0);
        DeleteSelectedCommand = new RelayCommand(() => RequestDelete(QuarantineItems.Where(q => q.IsSelected)), () => SelectedQuarantineCount > 0);
        ConfirmDeleteCommand = new RelayCommand(ConfirmDelete);
        RefreshQuarantineCommand = new RelayCommand(() => { ReloadQuarantine(); ShowToast("Список карантина обновлён"); });

        CheckUpdatesCommand = new RelayCommand(() => _ = CheckUpdatesAsync(true), () => CanCheckUpdates);
        UpdateActionCommand = new RelayCommand(() => _ = UpdateActionAsync(), () => CanUpdateAction);
        CancelUpdateCommand = new RelayCommand(CancelUpdateDownload, () => IsUpdateDownloading);
        DismissUpdateBannerCommand = new RelayCommand(() => { _updateBannerDismissed = true; RaiseUpdateState(); });

        // Engine events
        _engine.ProgressChanged += OnEngineProgress;
        _engine.LogReceived += OnEngineLog;
        _engine.CountersChanged += OnEngineCounters;
        _engine.ReviewRequested += OnEngineReviewRequested;
        _engine.Completed += OnEngineCompleted;

        // Selective stage options
        foreach (var s in AppData.Stages)
            StageOptions.Add(new StageOptionVm(s.Id, s.Name, s.Desc, true, OnStageOptionChanged));

        // Real quarantine storage (empty on a clean machine)
        ReloadQuarantine();
        UpdateQuarantineMeta();
        RaiseAll(nameof(IsScanPage), nameof(IsResultsPage), nameof(IsQuarantinePage), nameof(IsSettingsPage), nameof(IsAboutPage), nameof(IsReviewPage),
            nameof(IsScanDashboardVisible), nameof(IsScanRunningVisible), nameof(IsSelectivePanelVisible),
            nameof(HasLastScan), nameof(HeroTitle), nameof(HeroSummary), nameof(HeroStatusText), nameof(HealthLabel), nameof(HealthSub),
            nameof(HealthCaption), nameof(LastScanDateText), nameof(LastScanSummary),
            nameof(FoundText), nameof(NeutralizedText), nameof(SuspiciousText), nameof(SkippedText),
            nameof(ResultsEyebrow), nameof(ResultsSummary), nameof(HasResults), nameof(ShowResultsEmpty), nameof(ShowNoFilteredResults),
            nameof(ResultsEmptyTitle), nameof(ResultsEmptyText), nameof(FilterAllLabel), nameof(FilterThreatsLabel),
            nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel), nameof(ResultCountText),
            nameof(FilterIsAll), nameof(FilterIsThreats), nameof(FilterIsSuspicious), nameof(FilterIsSkipped),
            nameof(HasRebootPending), nameof(ShowRebootBanner), nameof(ShowStoppedBanner),
            nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
        RaiseUpdateState();
        _ = RunStartupUpdateFlowAsync();
    }

    // ===== Navigation =====
    public bool IsScanPage => _currentPage == "scan";
    public bool IsResultsPage => _currentPage == "results";
    public bool IsQuarantinePage => _currentPage == "quarantine";
    public bool IsSettingsPage => _currentPage == "settings";
    public bool IsAboutPage => _currentPage == "about";
    public bool IsReviewPage => _currentPage == "review";
    public bool IsReviewActive => _isReviewActive;
    public bool IsReviewLocked => _isReviewActive;

    public ICommand NavScanCommand { get; }
    public ICommand NavResultsCommand { get; }
    public ICommand NavQuarantineCommand { get; }
    public ICommand NavSettingsCommand { get; }
    public ICommand NavAboutCommand { get; }
    public ICommand NavReviewCommand { get; }

    private void Navigate(string page)
    {
        if (_isReviewActive && page != "review")
        {
            ShowToast("Сначала завершите обзор неизвестных угроз", warn: true);
            return;
        }
        if (page == "review" && !_isReviewActive) return;
        _currentPage = page;
        RaisePageFlags();
    }

    private void RaisePageFlags()
    {
        RaiseAll(nameof(IsScanPage), nameof(IsResultsPage), nameof(IsQuarantinePage), nameof(IsSettingsPage), nameof(IsAboutPage), nameof(IsReviewPage), nameof(ShowStoppedBanner));
    }

    // ===== Theme =====
    public bool IsDarkTheme => _isDarkTheme;
    public bool IsLightTheme => !_isDarkTheme;
    public ICommand SetDarkThemeCommand { get; }
    public ICommand SetLightThemeCommand { get; }

    private void SetTheme(bool dark)
    {
        if (_isDarkTheme == dark) return;
        _isDarkTheme = dark;
        Palette.IsDark = dark;
        if (Application.Current != null)
            Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        RaiseAll(nameof(IsDarkTheme), nameof(IsLightTheme));
        foreach (var vm in _effectiveResults) vm.RefreshTheme();
        foreach (var s in ScanStages) s.RefreshTheme();
        foreach (var r in ReviewItems) r.RefreshTheme();
        foreach (var q in QuarantineItems) q.RefreshTheme();
        RaiseAll(nameof(ToastBrush), nameof(LogModalBorder), nameof(UpdateStatusBrush));
        PersistSettings();
    }

    // ===== Settings / language =====
    public bool IsEnglish
    {
        get => _isEnglish;
        set { if (SetProperty(ref _isEnglish, value)) { RaiseAll(nameof(IsRussian), nameof(IsEnglishNoticeVisible)); PersistSettings(); } }
    }
    public bool IsRussian => !_isEnglish;
    public bool IsEnglishNoticeVisible => _isEnglish;
    public ICommand SetRuCommand { get; }
    public ICommand SetEnCommand { get; }

    public bool StatisticsEnabled
    {
        get => _statisticsEnabled;
        set { if (SetProperty(ref _statisticsEnabled, value)) PersistSettings(); }
    }

    public bool AutoAccept
    {
        get => _autoAccept;
        set { if (SetProperty(ref _autoAccept, value)) PersistSettings(); }
    }

    public ICommand OpenEulaCommand { get; }

    // ===== Toast =====
    public bool IsToastVisible { get => _toastVisible; private set => SetProperty(ref _toastVisible, value); }
    public string ToastText { get => _toastText; private set => SetProperty(ref _toastText, value); }
    public bool ToastIsWarn { get => _toastIsWarn; private set { if (SetProperty(ref _toastIsWarn, value)) OnPropertyChanged(nameof(ToastBrush)); } }
    public IBrush ToastBrush => Palette.Brush(ToastIsWarn ? "#FFC46B" : "#45E6A8", ToastIsWarn ? "#A35B00" : "#0E8A5F");
    public IBrush LogModalBorder => Palette.Brush("#3DFFFFFF", "#331E2350");

    public void ShowToast(string text, bool warn = false)
    {
        ToastText = text;
        ToastIsWarn = warn;
        IsToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ===== Modals =====
    public bool IsLogModalOpen { get => _isLogModalOpen; set => SetProperty(ref _isLogModalOpen, value); }
    public bool IsEulaModalOpen { get => _isEulaModalOpen; set => SetProperty(ref _isEulaModalOpen, value); }
    public bool IsRebootModalOpen { get => _isRebootModalOpen; set => SetProperty(ref _isRebootModalOpen, value); }
    public bool IsDeleteModalOpen { get => _isDeleteModalOpen; set => SetProperty(ref _isDeleteModalOpen, value); }
    public string DeleteModalText { get => _deleteModalText; set => SetProperty(ref _deleteModalText, value); }
    public ICommand CloseModalCommand { get; }
    public ICommand ConfirmRebootCommand { get; }
    public ICommand ConfirmDeleteCommand { get; }
    public string LogFilePath => string.IsNullOrEmpty(_engine.LogFilePath) ? "Журнал появится после первой проверки" : _engine.LogFilePath;

    public void CloseModals()
    {
        IsLogModalOpen = false;
        IsEulaModalOpen = false;
        IsRebootModalOpen = false;
        IsDeleteModalOpen = false;
    }

    private void ConfirmReboot()
    {
        IsRebootModalOpen = false;
        if (!OperatingSystem.IsWindows())
        {
            ShowToast("Перезагрузка недоступна в тестовой среде (не Windows)", warn: true);
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = "/r /t 0",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            _rebootDone = true;
            foreach (var vm in _effectiveResults) vm.SetRebootDone(true);
            RaiseAll(nameof(HasRebootPending), nameof(ShowRebootBanner), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
            ShowToast("Перезагрузка запрошена: объекты будут удалены при старте системы");
        }
        catch (Exception ex)
        {
            ShowToast("Не удалось инициировать перезагрузку: " + ex.Message, warn: true);
        }
    }

    // ===== Scan: settings on scan page =====
    public bool IsSelectiveOpen
    {
        get => _isSelectiveOpen;
        set { if (SetProperty(ref _isSelectiveOpen, value)) OnPropertyChanged(nameof(IsSelectivePanelVisible)); }
    }
    public bool IsSelectivePanelVisible => _isSelectiveOpen && !IsScanRunning && !IsScanStopped;
    public ICommand ToggleSelectiveCommand { get; }
    public ICommand StartQuickCommand { get; }
    public ICommand StartFullCommand { get; }
    public ICommand StartSelectiveCommand { get; }

    public bool AllStagesSelected
    {
        get => StageOptions.Count > 0 && StageOptions.All(s => s.IsEnabled);
        set
        {
            foreach (var s in StageOptions) s.IsEnabled = value;
            OnStageOptionChanged();
        }
    }

    private void OnStageOptionChanged()
    {
        OnPropertyChanged(nameof(AllStagesSelected));
        (StartSelectiveCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    public double ScanDepth
    {
        get => _scanDepth;
        set
        {
            var rounded = Math.Round(Math.Clamp(value, 1, 16));
            if (SetProperty(ref _scanDepth, rounded)) OnPropertyChanged(nameof(DepthText));
        }
    }
    public string DepthText => $"Глубина сканирования: {_scanDepth:0}";
    public string Folder { get => _folder; set => SetProperty(ref _folder, value); }
    public bool ScanOnly { get => _scanOnly; set => SetProperty(ref _scanOnly, value); }
    public bool ScanAllDrives { get => _scanAllDrives; set => SetProperty(ref _scanAllDrives, value); }
    public bool RemoveEmptyTasks { get => _removeEmptyTasks; set => SetProperty(ref _removeEmptyTasks, value); }
    public bool VerboseLog { get => _verboseLog; set => SetProperty(ref _verboseLog, value); }

    // ===== Scan state =====
    public bool IsScanRunning
    {
        get => _isScanRunning;
        private set
        {
            if (SetProperty(ref _isScanRunning, value))
            {
                RaiseAll(nameof(IsScanStopped), nameof(IsScanDashboardVisible), nameof(IsScanRunningVisible), nameof(IsSelectivePanelVisible), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
                (StopScanCommand as RelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }
    public bool IsScanStopped
    {
        get => _isScanStopped;
        private set
        {
            if (SetProperty(ref _isScanStopped, value))
                RaiseAll(nameof(IsScanDashboardVisible), nameof(IsScanRunningVisible), nameof(IsSelectivePanelVisible), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush), nameof(ScanRunningTitle), nameof(ScanRunningSubtitle), nameof(ScanHeaderEyebrow));
        }
    }
    public bool IsScanDashboardVisible => !_isScanRunning && !_isScanStopped;
    public bool IsScanRunningVisible => _isScanRunning || _isScanStopped;
    public bool IsScanRunningOrStopped => IsScanRunningVisible;
    public string StatusText
    {
        get
        {
            if (_isReviewActive) return "Требуется решение";
            if (IsScanRunning) return "Идёт проверка";
            if (IsScanStopped) return "Проверка остановлена";
            if (HasRebootPending) return "Требуется перезагрузка";
            return "Готов к проверке";
        }
    }
    public bool StatusIsWarn => !IsScanRunning && (_isReviewActive || IsScanStopped || HasRebootPending);
    public IBrush NavStatusBrush => Palette.Brush(IsScanRunning ? "#35E0C8" : StatusIsWarn ? "#FFC46B" : "#45E6A8", IsScanRunning ? "#0D9488" : StatusIsWarn ? "#A35B00" : "#0E8A5F");

    public double ScanProgress
    {
        get => _scanProgress;
        private set
        {
            if (SetProperty(ref _scanProgress, value))
                RaiseAll(nameof(ScanProgressPercentText));
        }
    }
    public string ScanProgressPercentText => $"{Math.Round(_scanProgress):0}%";
    public string CurrentStageLabel { get => _currentStageLabel; private set => SetProperty(ref _currentStageLabel, value); }
    public string CurrentItem { get => _currentItem; private set => SetProperty(ref _currentItem, value); }
    public string ElapsedText
    {
        get => _elapsedText;
        private set { if (SetProperty(ref _elapsedText, value)) RaiseAll(nameof(HeroSummary), nameof(LastScanSummary)); }
    }
    public string ProcessedText => $"Объектов обработано: {_processedCount}";
    public ICommand StopScanCommand { get; }
    public ICommand ResetIdleCommand { get; }
    public ICommand OpenResultsCommand { get; }
    public ICommand OpenLogCommand { get; }
    public ICommand LogsFolderCommand { get; }
    public ICommand GoQuarantineCommand { get; }
    public ICommand GoScanCommand { get; }

    public string ScanHeaderEyebrow => $"{ModeLabel(_mode)} проверка · глубина {CurrentDepthForDisplay()}" + (string.IsNullOrWhiteSpace(_folder) || _mode != ScanMode.Selective ? "" : $" · {_folder}");
    public string ScanRunningTitle => IsScanStopped ? "Проверка остановлена" : (_isReviewActive ? "Обзор неизвестных объектов" : "Идёт проверка системы");
    public string ScanRunningSubtitle => IsScanStopped
        ? "Процесс проверки прерван. Уже найденные объекты сохранены в результатах."
        : "Не закрывайте окно. Проверку можно остановить — найденные объекты останутся в результатах.";

    private int CurrentDepthForDisplay() => _mode == ScanMode.Full ? 16 : _mode == ScanMode.Selective ? (int)_scanDepth : 8;
    public static string ModeLabel(ScanMode mode) => mode switch
    {
        ScanMode.Quick => "Быстрая",
        ScanMode.Full => "Полная",
        _ => "Выборочная",
    };

    // Counters
    public int Found { get => _found; private set { if (SetProperty(ref _found, value)) OnPropertyChanged(nameof(FoundText)); } }
    public int Neutralized { get => _neutralized; private set { if (SetProperty(ref _neutralized, value)) OnPropertyChanged(nameof(NeutralizedText)); } }
    public int Suspicious { get => _suspicious; private set { if (SetProperty(ref _suspicious, value)) OnPropertyChanged(nameof(SuspiciousText)); } }
    public int Skipped { get => _skipped; private set { if (SetProperty(ref _skipped, value)) OnPropertyChanged(nameof(SkippedText)); } }
    public string FoundText => Found.ToString();
    public string NeutralizedText => Neutralized.ToString();
    public string SuspiciousText => Suspicious.ToString();
    public string SkippedText => Skipped.ToString();

    // Health hero
    public double HealthScore { get; private set; }
    public string HealthLabel => Math.Round(HealthScore).ToString("0");
    public string HealthSub => "из 100";
    public string HealthCaption => !_hasLastScan ? "Нет данных" : HealthScore >= 80 ? "Хорошее состояние" : "Требует внимания";
    public bool HasLastScan => _hasLastScan;
    public string HeroStatusText => !string.IsNullOrEmpty(_lastScanError) ? "Ошибка проверки" : _hasLastScan ? "Последняя проверка завершена" : "Готов к проверке";
    public string HeroTitle => !string.IsNullOrEmpty(_lastScanError) ? "Проверка не завершилась" : !_hasLastScan ? "Система ещё не проверялась" : HealthScore >= 80 ? "Система под контролем" : "Система требует внимания";
    public string HeroSummary => !string.IsNullOrEmpty(_lastScanError)
        ? _lastScanError
        : !_hasLastScan
            ? "Запустите проверку, чтобы оценить состояние системы и получить индекс здоровья."
            : $"Последняя проверка: {_lastScanTime:dd.MM.yyyy HH:mm} · {ModeLabel(_mode)} режим. Обезврежено {Neutralized} из {Found} найденных объектов.";
    public string LastScanDateText => _hasLastScan && _lastScanTime.HasValue ? _lastScanTime.Value.ToString("dd.MM.yyyy · HH:mm") : "ещё не выполнялась";
    public string LastScanSummary => _hasLastScan
        ? $"{ModeLabel(_mode)} режим · {ElapsedText} · найдено {Found} объектов"
        : "Запустите проверку, чтобы увидеть сводку и список найденных объектов.";

    private async Task StartScanAsync(ScanMode mode)
    {
        if (IsScanRunning) return;
        var enabled = mode == ScanMode.Selective
            ? StageOptions.Where(s => s.IsEnabled).Select(s => s.Id).ToList()
            : AppData.Stages.Select(s => s.Id).ToList();
        if (enabled.Count == 0)
        {
            ShowToast("Выберите хотя бы один этап проверки", warn: true);
            return;
        }

        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();
        _mode = mode;
        _isReviewActive = false;
        _rebootDone = false;
        _hasLastScan = false;
        _lastScanTime = null;
        _lastScanError = "";
        _lastResults.Clear();
        _effectiveResults.Clear();
        Results.Clear();
        ReviewItems.Clear();
        SelectedBulkAction = ReviewItemVm.Placeholder;
        _filter = "all";
        _processedCount = 0;
        _scanProgress = 0;
        _currentItem = "";
        _currentStageLabel = "";
        _elapsedText = "00:00";
        _found = _neutralized = _suspicious = _skipped = 0;
        HealthScore = 0;
        LogEntries.Clear();
        LogTail.Clear();
        OnPropertyChanged(nameof(HasLog));
        ScanStages.Clear();
        foreach (var s in AppData.Stages)
        {
            int idx = Array.FindIndex(AppData.Stages, x => x.Id == s.Id);
            ScanStages.Add(new StageVm(s.Id, idx, s.Name, s.Desc, enabled.Contains(s.Id) ? EngineStageStatus.Pending : EngineStageStatus.Skipped));
        }
        IsScanStopped = false;
        IsSelectiveOpen = false;
        IsScanRunning = true;
        _currentPage = "scan";
        RaisePageFlags();
        RaiseAll(nameof(ScanHeaderEyebrow), nameof(ScanRunningTitle), nameof(ScanRunningSubtitle), nameof(CurrentStageLabel), nameof(CurrentItem),
            nameof(ProcessedText), nameof(ElapsedText), nameof(ScanProgress), nameof(ScanProgressPercentText),
            nameof(Found), nameof(Neutralized), nameof(Suspicious), nameof(Skipped), nameof(FoundText), nameof(NeutralizedText), nameof(SuspiciousText), nameof(SkippedText),
            nameof(HealthScore), nameof(HealthLabel), nameof(HealthCaption), nameof(HasLastScan), nameof(HeroTitle), nameof(HeroSummary), nameof(HeroStatusText),
            nameof(LastScanDateText), nameof(LastScanSummary), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush),
            nameof(ResultsSummary), nameof(ResultsEyebrow), nameof(HasResults), nameof(ShowResultsEmpty), nameof(ShowNoFilteredResults),
            nameof(ResultsEmptyTitle), nameof(ResultsEmptyText), nameof(FilterAllLabel), nameof(FilterThreatsLabel),
            nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel), nameof(ResultCountText),
            nameof(FilterIsAll), nameof(FilterIsThreats), nameof(FilterIsSuspicious), nameof(FilterIsSkipped),
            nameof(HasRebootPending), nameof(ShowRebootBanner));

        var request = new ScanRequest(
            mode,
            enabled,
            CurrentDepthForDisplay(),
            mode == ScanMode.Selective ? _folder : "",
            mode == ScanMode.Selective && _scanOnly,
            mode == ScanMode.Selective && _scanAllDrives,
            mode == ScanMode.Selective && _removeEmptyTasks,
            mode == ScanMode.Selective && _verboseLog,
            _autoAccept);

        _scanWatch.Restart();
        _scanTimer.Start();
        ShowToast($"Запущена {ModeLabel(mode).ToLowerInvariant()} проверка");
        try
        {
            await _engine.StartAsync(request, _scanCts.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            ShowToast("Не удалось запустить проверку: " + ex.Message, warn: true);
            IsScanRunning = false;
        }
    }

    private void StopScan()
    {
        if (!IsScanRunning) return;
        ShowToast("Останавливаем проверку…", warn: true);
        _engine.Stop();
    }

    private void ResetToIdle()
    {
        _isScanStopped = false;
        _isScanRunning = false;
        _isReviewActive = false;
        _hasLastScan = false;
        _lastScanTime = null;
        _lastScanError = "";
        _lastResults.Clear();
        _effectiveResults.Clear();
        Results.Clear();
        ReviewItems.Clear();
        SelectedBulkAction = ReviewItemVm.Placeholder;
        LogEntries.Clear();
        LogTail.Clear();
        OnPropertyChanged(nameof(HasLog));
        ScanStages.Clear();
        _scanProgress = 0;
        _currentItem = "";
        _currentStageLabel = "";
        _elapsedText = "00:00";
        _processedCount = 0;
        _found = _neutralized = _suspicious = _skipped = 0;
        HealthScore = 0;
        _scanWatch.Reset();
        _scanTimer.Stop();
        RaiseAll(nameof(IsScanStopped), nameof(IsScanRunning), nameof(IsScanDashboardVisible), nameof(IsScanRunningVisible), nameof(IsReviewActive), nameof(IsReviewLocked),
            nameof(HasLastScan), nameof(HeroStatusText), nameof(HeroTitle), nameof(HeroSummary), nameof(HealthScore), nameof(HealthLabel), nameof(HealthSub), nameof(HealthCaption),
            nameof(LastScanDateText), nameof(LastScanSummary), nameof(ScanRunningTitle), nameof(ScanRunningSubtitle), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush),
            nameof(Found), nameof(Neutralized), nameof(Suspicious), nameof(Skipped), nameof(FoundText), nameof(NeutralizedText), nameof(SuspiciousText), nameof(SkippedText),
            nameof(FilterAllLabel), nameof(FilterThreatsLabel), nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel), nameof(ResultCountText),
            nameof(HasResults), nameof(ShowResultsEmpty), nameof(ShowNoFilteredResults), nameof(ResultsSummary), nameof(ResultsEyebrow), nameof(ResultsEmptyTitle), nameof(ResultsEmptyText),
            nameof(HasRebootPending), nameof(ShowRebootBanner), nameof(ShowStoppedBanner));
    }

    // ===== Engine event handlers (already marshalled to UI thread by adapter) =====
    private void OnEngineProgress(object? sender, EngineProgressEventArgs e)
    {
        var stage = ScanStages.FirstOrDefault(s => s.Id == e.StageId);
        if (stage != null)
        {
            stage.Status = e.Status;
            if (e.Status == EngineStageStatus.Active)
            {
                stage.Progress = e.StagePercent;
                if (!string.IsNullOrEmpty(e.CurrentItem)) stage.Note = e.CurrentItem;
                if (e.IsStageStart || !string.IsNullOrEmpty(e.CurrentItem))
                    CurrentStageLabel = $"{e.StageNumber}/{e.StageCount} · {stage.Name}";
            }
            else if (e.Status == EngineStageStatus.Done)
            {
                stage.Progress = 100;
            }
            else if (e.Status == EngineStageStatus.Stopped)
            {
                stage.Progress = e.StagePercent;
            }
        }
        if (!string.IsNullOrEmpty(e.CurrentItem))
        {
            CurrentItem = e.CurrentItem;
            _processedCount++;
            OnPropertyChanged(nameof(ProcessedText));
        }
        ScanProgress = e.OverallPercent;
        ElapsedText = FormatElapsed(_scanWatch.Elapsed);
    }

    private void OnEngineLog(object? sender, EngineLogEventArgs e)
    {
        AddLogLine(e.Text, e.Tone);
    }

    private void OnEngineCounters(object? sender, EngineCountersEventArgs e)
    {
        Found = e.Found;
        Neutralized = e.Neutralized;
        Suspicious = e.Suspicious;
        Skipped = e.Skipped;
    }

    private void OnEngineReviewRequested(object? sender, EngineReviewEventArgs e)
    {
        ReviewItems.Clear();
        foreach (var item in e.Items)
            ReviewItems.Add(new ReviewItemVm(item, OnReviewChoiceChanged));
        _suppressBulk = true;
        SelectedBulkAction = ReviewItemVm.Placeholder;
        _suppressBulk = false;
        _isReviewActive = true;
        _currentPage = "review";
        RaisePageFlags();
        RaiseAll(nameof(IsReviewActive), nameof(IsReviewLocked), nameof(ReviewCountText), nameof(ReviewNavBadge), nameof(CanApplyReview),
            nameof(ScanRunningTitle), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
        (ApplyReviewCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    private void OnEngineCompleted(object? sender, EngineCompletedEventArgs e)
    {
        _scanWatch.Stop();
        _scanTimer.Stop();
        ElapsedText = FormatElapsed(_scanWatch.Elapsed);
        _isScanRunning = false;
        IsScanRunning = false;
        _isReviewActive = false;
        ReviewItems.Clear();
        _suppressBulk = true;
        SelectedBulkAction = ReviewItemVm.Placeholder;
        _suppressBulk = false;

        string scanError = e.Error ?? "";
        _lastScanError = scanError;
        if (!string.IsNullOrEmpty(scanError))
        {
            _hasLastScan = false;
            _lastScanTime = null;
            _lastResults.Clear();
            _effectiveResults.Clear();
            Results.Clear();
            HealthScore = 0;
        }
        else
        {
            _hasLastScan = true;
            _lastScanTime = DateTime.Now;
            _lastResults.Clear();
            _lastResults.AddRange(e.Results);
            RebuildResultRows();
            RecomputeHealth();
        }
        IsScanStopped = e.Stopped;
        _currentPage = e.Stopped ? "scan" : "results";
        RaisePageFlags();
        RaiseAll(nameof(IsReviewActive), nameof(IsReviewLocked), nameof(ReviewCountText), nameof(ReviewNavBadge),
            nameof(HasLastScan), nameof(HeroStatusText), nameof(HeroTitle), nameof(HeroSummary), nameof(HealthScore), nameof(HealthLabel), nameof(HealthSub), nameof(HealthCaption),
            nameof(LastScanDateText), nameof(LastScanSummary), nameof(ScanRunningTitle), nameof(ScanRunningSubtitle),
            nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush), nameof(LogFilePath),
            nameof(ResultsSummary), nameof(ResultsEyebrow), nameof(HasResults), nameof(ShowResultsEmpty), nameof(ShowNoFilteredResults),
            nameof(ResultsEmptyTitle), nameof(ResultsEmptyText), nameof(FilterAllLabel), nameof(FilterThreatsLabel),
            nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel), nameof(ResultCountText),
            nameof(FilterIsAll), nameof(FilterIsThreats), nameof(FilterIsSuspicious), nameof(FilterIsSkipped),
            nameof(HasRebootPending), nameof(ShowRebootBanner), nameof(ShowStoppedBanner));
        (ApplyReviewCommand as RelayCommand)?.RaiseCanExecuteChanged();
        ReloadQuarantine();

        if (!string.IsNullOrEmpty(scanError))
            ShowToast(scanError, warn: true);
        else if (e.Stopped)
            ShowToast("Проверка остановлена. Найденные объекты сохранены в результатах.", warn: true);
        else
            AddLogLine($"[i] Проверка завершена. Найдено объектов: {_found}, обезврежено: {_neutralized}", "info");
    }

    private string FormatElapsed(TimeSpan t)
    {
        int s = Math.Max(0, (int)Math.Floor(t.TotalSeconds));
        return $"{s / 60:00}:{s % 60:00}";
    }

    private void AddLogLine(string text, string? tone = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string t = tone ?? (text.StartsWith("[!!!]") ? "danger"
            : text.StartsWith("[!!]") ? "warn"
            : text.StartsWith("[+]") ? "ok"
            : text.StartsWith("[!") ? "warn"
            : "info");
        var entry = new LogEntryVm { Time = DateTime.Now.ToString("HH:mm:ss"), Text = text, Tone = t };
        LogEntries.Add(entry);
        while (LogEntries.Count > 300) LogEntries.RemoveAt(0);
        if (LogEntries.Count == 1) OnPropertyChanged(nameof(HasLog));
        LogTail.Add(entry);
        while (LogTail.Count > 17) LogTail.RemoveAt(0);
    }

    // ===== Results & counters =====
    private void RecomputeHealth()
    {
        bool rebootPending = !_rebootDone && _effectiveResults.Any(r => r.Def.Reboot);
        HealthScore = _hasLastScan ? Math.Max(0, 100 - Skipped * 5 - Suspicious * 3 - (rebootPending ? 3 : 0)) : 0;
    }

    private void RebuildResultRows()
    {
        _effectiveResults.Clear();
        foreach (var def in _lastResults)
        {
            string outcome = def.Outcome;
            if (outcome != "suspicious" && outcome != "skipped") outcome = "neutralized";
            var vm = new ResultVm(def, string.IsNullOrEmpty(def.Action) ? "—" : def.Action, outcome);
            vm.SetRebootDone(_rebootDone);
            _effectiveResults.Add(vm);
        }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        IEnumerable<ResultVm> query = _effectiveResults;
        query = _filter switch
        {
            "threats" => query.Where(r => r.Severity is "critical" or "high"),
            "suspicious" => query.Where(r => r.Severity == "medium"),
            "skipped" => query.Where(r => r.Outcome == "skipped"),
            _ => query,
        };
        Results.Clear();
        foreach (var r in query) Results.Add(r);
        RaiseAll(nameof(FilterIsAll), nameof(FilterIsThreats), nameof(FilterIsSuspicious), nameof(FilterIsSkipped),
            nameof(ResultCountText), nameof(ShowResultsEmpty), nameof(HasResults), nameof(ShowNoFilteredResults),
            nameof(FilterAllLabel), nameof(FilterThreatsLabel), nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel),
            nameof(HasRebootPending), nameof(ShowRebootBanner), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
    }

    private void SetFilter(string filter)
    {
        _filter = filter;
        ApplyFilter();
    }

    public int FilterAllCount => _effectiveResults.Count;
    public int FilterThreatsCount => _effectiveResults.Count(r => r.Severity is "critical" or "high");
    public int FilterSuspiciousCount => _effectiveResults.Count(r => r.Severity == "medium");
    public int FilterSkippedCount => _effectiveResults.Count(r => r.Outcome == "skipped");
    public string FilterAllLabel => $"Все  {FilterAllCount}";
    public string FilterThreatsLabel => $"Угрозы  {FilterThreatsCount}";
    public string FilterSuspiciousLabel => $"Подозрительные  {FilterSuspiciousCount}";
    public string FilterSkippedLabel => $"Пропущенные  {FilterSkippedCount}";
    public string ResultCountText => $"Показано {Results.Count} из {_effectiveResults.Count}";
    public bool FilterIsAll => _filter == "all";
    public bool FilterIsThreats => _filter == "threats";
    public bool FilterIsSuspicious => _filter == "suspicious";
    public bool FilterIsSkipped => _filter == "skipped";
    public ICommand SetFilterAllCommand { get; }
    public ICommand SetFilterThreatsCommand { get; }
    public ICommand SetFilterSuspiciousCommand { get; }
    public ICommand SetFilterSkippedCommand { get; }

    public bool ShowNoFilteredResults => _effectiveResults.Count > 0 && Results.Count == 0;
    public bool HasResults => _effectiveResults.Count > 0;
    public bool ShowResultsEmpty => _effectiveResults.Count == 0;
    public string ResultsEmptyTitle => !string.IsNullOrEmpty(_lastScanError)
        ? "Проверка завершилась с ошибкой"
        : _hasLastScan ? "Вредоносных и подозрительных объектов не найдено" : "Проверка ещё не запускалась";
    public string ResultsEmptyText => !string.IsNullOrEmpty(_lastScanError)
        ? _lastScanError
        : _hasLastScan
            ? "Система выглядит чистой. При желании запустите полную проверку с глубоким сканированием дисков."
            : "Запустите быструю или полную проверку, чтобы увидеть здесь список найденных объектов.";
    public string ResultsEyebrow => !string.IsNullOrEmpty(_lastScanError)
        ? "Последняя проверка · ошибка"
        : _hasLastScan
            ? $"Последняя проверка · {ModeLabel(_mode)} · {(_lastScanTime.HasValue ? _lastScanTime.Value.ToString("dd.MM.yyyy HH:mm") : "")}"
            : "Проверка ещё не выполнялась";
    public string ResultsSummary => !string.IsNullOrEmpty(_lastScanError)
        ? _lastScanError
        : _effectiveResults.Count == 0
            ? "Объектов не найдено."
            : $"Найдено {Found} объектов: {Neutralized} обезврежено, {Suspicious} подозрительных, {Skipped} пропущено.";
    public bool HasRebootPending => !_rebootDone && _effectiveResults.Any(r => r.Def.Reboot);
    public bool ShowRebootBanner => HasRebootPending;
    public bool ShowStoppedBanner => IsScanStopped && IsResultsPage;
    public bool RebootBannerVisible => HasRebootPending;
    public ICommand RequestRebootCommand { get; }

    // ===== Review =====
    public string ReviewCountText
    {
        get
        {
            int n = ReviewItems.Count;
            string word = n % 10 == 1 && n % 100 != 11 ? "объект" : (n % 10 is >= 2 and <= 4 && !(n % 100 is >= 12 and <= 14)) ? "объекта" : "объектов";
            return $"{n} {word}";
        }
    }
    public string ReviewNavBadge => ReviewItems.Count.ToString();
    public bool CanApplyReview => ReviewItems.Count > 0 && ReviewItems.All(r => r.IsChosen);
    public string SelectedBulkAction
    {
        get => _selectedBulkAction;
        set
        {
            if (!SetProperty(ref _selectedBulkAction, value)) return;
            if (_suppressBulk) return;
            if (string.IsNullOrEmpty(value) || value == ReviewItemVm.Placeholder) return;
            foreach (var item in ReviewItems) item.SelectedActionLabel = value;
            var act = AppData.ReviewActions.FirstOrDefault(a => a.Label == value);
            ShowToast($"Действие «{act?.Label ?? value}» выбрано для всех объектов");
        }
    }
    public ICommand ApplyReviewCommand { get; }
    public ICommand RecommendedReviewCommand { get; }
    public ICommand SkipAllReviewCommand { get; }

    private void OnReviewChoiceChanged()
    {
        OnPropertyChanged(nameof(CanApplyReview));
        (ApplyReviewCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    private void ApplyReview(string kind)
    {
        if (ReviewItems.Count == 0) return;
        var decisions = new Dictionary<string, string>();
        if (kind == "recommended")
        {
            foreach (var item in ReviewItems) decisions[item.Id] = item.Item.Recommended;
        }
        else if (kind == "skipall")
        {
            foreach (var item in ReviewItems) decisions[item.Id] = "skip";
        }
        else
        {
            if (!CanApplyReview) { ShowToast("Выберите действие для каждого объекта", warn: true); return; }
            foreach (var item in ReviewItems) decisions[item.Id] = item.SelectedActionValue;
        }

        _isReviewActive = false;
        _engine.SubmitReview(decisions);
        ReviewItems.Clear();
        _suppressBulk = true;
        SelectedBulkAction = ReviewItemVm.Placeholder;
        _suppressBulk = false;
        _currentPage = "scan";
        RaisePageFlags();
        RaiseAll(nameof(IsReviewActive), nameof(IsReviewLocked), nameof(ReviewNavBadge), nameof(ReviewCountText), nameof(CanApplyReview),
            nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush), nameof(ScanRunningTitle));
        (ApplyReviewCommand as RelayCommand)?.RaiseCanExecuteChanged();
        if (kind == "recommended") ShowToast("Применены рекомендуемые действия");
        else if (kind == "skipall") ShowToast("Все неизвестные объекты пропущены");
        else ShowToast("Выбранные действия применены");
    }

    // ===== Quarantine (real QuarantineManager) =====
    public int QuarantineCount => QuarantineItems.Count;
    public bool HasQuarantine => QuarantineItems.Count > 0;
    public bool IsQuarantineEmpty => QuarantineItems.Count == 0;
    public int SelectedQuarantineCount => QuarantineItems.Count(q => q.IsSelected);
    public string SelectedQuarantineText => $"Выбрано: {SelectedQuarantineCount}";
    public string QuarantineCountText => QuarantineItems.Count.ToString();
    public bool AllQuarantineSelected
    {
        get => QuarantineItems.Count > 0 && QuarantineItems.All(q => q.IsSelected);
        set
        {
            _suppressQuarantineSync = true;
            foreach (var q in QuarantineItems)
            {
                q.IsSelected = value;
                q.RefreshSelection();
            }
            _suppressQuarantineSync = false;
            UpdateQuarantineMeta();
        }
    }
    public ICommand ToggleQuarantineAllCommand { get; }
    public ICommand RestoreOneCommand { get; }
    public ICommand DeleteOneCommand { get; }
    public ICommand RestoreSelectedCommand { get; }
    public ICommand DeleteSelectedCommand { get; }
    public ICommand RefreshQuarantineCommand { get; }

    private void ReloadQuarantine()
    {
        _suppressQuarantineSync = true;
        QuarantineItems.Clear();
        foreach (var item in _engine.GetQuarantineItems())
            QuarantineItems.Add(new QuarantineItemVm(item, qv => RestoreItems(new[] { qv }), qv => RequestDelete(new[] { qv }), OnQuarantineSelectionChanged));
        _suppressQuarantineSync = false;
        UpdateQuarantineMeta();
    }

    private void ToggleQuarantineAll()
    {
        AllQuarantineSelected = !AllQuarantineSelected;
    }

    private void OnQuarantineSelectionChanged()
    {
        if (_suppressQuarantineSync) return;
        UpdateQuarantineMeta();
    }

    private void UpdateQuarantineMeta()
    {
        RaiseAll(nameof(QuarantineCount), nameof(HasQuarantine), nameof(IsQuarantineEmpty), nameof(SelectedQuarantineCount),
            nameof(SelectedQuarantineText), nameof(QuarantineCountText), nameof(AllQuarantineSelected));
        (RestoreSelectedCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (DeleteSelectedCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    private void RestoreItems(IEnumerable<QuarantineItemVm> items)
    {
        var list = items.ToList();
        if (list.Count == 0) return;
        int restored = 0;
        string lastError = "";
        string lastRestoredTitle = "";
        foreach (var q in list)
        {
            if (_engine.RestoreQuarantineItem(q.Item, out string error))
            {
                QuarantineItems.Remove(q);
                q.IsSelected = false;
                restored++;
                lastRestoredTitle = q.Title;
            }
            else
            {
                lastError = error;
            }
        }
        UpdateQuarantineMeta();
        if (restored > 0)
        {
            if (restored == 1) ShowToast($"Объект восстановлен: {lastRestoredTitle}");
            else ShowToast($"Восстановлено объектов: {restored}");
        }
        else
        {
            ShowToast(string.IsNullOrEmpty(lastError) ? "Не удалось восстановить объект" : lastError, warn: true);
        }
    }

    private void RestoreSelected()
    {
        RestoreItems(QuarantineItems.Where(q => q.IsSelected).ToList());
    }

    private void RequestDelete(IEnumerable<QuarantineItemVm> items)
    {
        var list = items.ToList();
        if (list.Count == 0) return;
        _pendingDeleteIds.Clear();
        _pendingDeleteIds.AddRange(list.Select(q => q.Id));
        DeleteModalText = list.Count == 1
            ? "Выбран 1 объект. Удалённые из карантина объекты восстановить не получится."
            : $"Выбрано объектов: {list.Count}. Удалённые из карантина объекты восстановить не получится.";
        IsDeleteModalOpen = true;
    }

    private void ConfirmDelete()
    {
        var removed = QuarantineItems.Where(q => _pendingDeleteIds.Contains(q.Id)).ToList();
        int deleted = 0;
        string lastError = "";
        string lastDeletedTitle = "";
        foreach (var q in removed)
        {
            if (_engine.DeleteQuarantineItem(q.Item, out string error))
            {
                QuarantineItems.Remove(q);
                deleted++;
                lastDeletedTitle = q.Title;
            }
            else lastError = error;
        }
        _pendingDeleteIds.Clear();
        IsDeleteModalOpen = false;
        UpdateQuarantineMeta();
        if (deleted > 0)
            ShowToast(deleted == 1 ? $"Объект удалён из карантина безвозвратно: {lastDeletedTitle}" : $"Удалено объектов из карантина: {deleted}");
        else
            ShowToast(string.IsNullOrEmpty(lastError) ? "Не удалось удалить объект из карантина" : lastError, warn: true);
    }

    // ===== About =====
    public string Version => AppInfo.Version;
    public string VersionText => AppInfo.VersionText;
    public string FooterText => $"MinerSearch {AppInfo.VersionText} · Aurora UI · Avalonia 11";
    public string EulaIntroText => $"MinerSearch {AppInfo.VersionText} — вспомогательная программа для поиска и удаления скрытых майнеров. Программа не является полноценной заменой антивируса.";
    public string DeviceId => AppData.DeviceId;

    // ===== Автообновление =====
    public string UpdateStatusText { get => _updateStatusText; private set => SetProperty(ref _updateStatusText, value); }
    public string UpdateLastCheckedText => _lastUpdateCheck.HasValue
        ? $"Последняя проверка: {_lastUpdateCheck.Value.ToLocalTime():dd.MM.yyyy HH:mm}"
        : "Проверка ещё не выполнялась";

    public IBrush UpdateStatusBrush => _updateStatusTone switch
    {
        "error" => Palette.Danger,
        "ok" => Palette.Ok,
        "warn" => Palette.Warn,
        _ => Palette.Accent,
    };

    public bool IsUpdateChecking { get => _isUpdateChecking; private set => SetProperty(ref _isUpdateChecking, value); }
    public bool IsUpdateDownloading { get => _isUpdateDownloading; private set => SetProperty(ref _isUpdateDownloading, value); }
    public bool IsUpdateInstalling { get => _isUpdateInstalling; private set => SetProperty(ref _isUpdateInstalling, value); }
    public bool IsUpdateDownloaded { get => _isUpdateDownloaded; private set => SetProperty(ref _isUpdateDownloaded, value); }
    public double UpdateProgressPercent { get => _updateProgress; private set => SetProperty(ref _updateProgress, value); }
    public string UpdateProgressText { get => _updateProgressText; private set => SetProperty(ref _updateProgressText, value); }

    public bool HasAvailableUpdate => _availableUpdate != null;
    public bool HasUpdateNotes => UpdateNotes.Count > 0;
    public bool IsUpdateAvailable => _availableUpdate != null;
    public bool IsUpdateActionVisible => _availableUpdate != null && !_isUpdateInstalling;
    public bool IsUpdateProgressVisible => _isUpdateDownloading || _isUpdateDownloaded || _isUpdateInstalling;
    public string AvailableVersionText => _availableUpdate != null ? "v" + _availableUpdate.Version : "";
    public string UpdateBannerText
    {
        get
        {
            if (_availableUpdate == null) return "";
            if (_isUpdateInstalling) return $"Установка обновления v{_availableUpdate.Version}…";
            if (_isUpdateDownloading) return $"Загрузка обновления v{_availableUpdate.Version}… {Math.Round(_updateProgress):0}%";
            if (_isUpdateDownloaded) return $"Обновление v{_availableUpdate.Version} загружено и проверено";
            return $"Доступно обновление v{_availableUpdate.Version}";
        }
    }
    public string BannerButtonText
    {
        get
        {
            if (_isUpdateDownloaded) return "Установить и перезапустить";
            if (_isUpdateDownloading) return "Загрузка…";
            return "Обновить";
        }
    }
    public string UpdateActionText
    {
        get
        {
            if (_isUpdateInstalling) return "Установка…";
            if (_isUpdateDownloading) return "Загрузка…";
            if (_isUpdateDownloaded) return "Установить и перезапустить";
            return "Скачать и установить";
        }
    }
    public bool ShowUpdateBanner => _availableUpdate != null && !_updateBannerDismissed;
    public bool CanCheckUpdates => !_isUpdateChecking && !_isUpdateDownloading && !_isUpdateInstalling;
    public bool CanUpdateAction => _availableUpdate != null && !_isUpdateChecking && !_isUpdateDownloading && !_isUpdateInstalling;

    public bool AutoCheckUpdates
    {
        get => _autoCheckUpdates;
        set { if (SetProperty(ref _autoCheckUpdates, value)) PersistSettings(); }
    }

    public bool AutoInstallUpdates
    {
        get => _autoInstallUpdates;
        set { if (SetProperty(ref _autoInstallUpdates, value)) PersistSettings(); }
    }

    public string GitHubToken
    {
        get => _gitHubToken;
        set { if (SetProperty(ref _gitHubToken, value ?? "")) PersistSettings(); }
    }

    public string CurrentVersionText => AppInfo.VersionText;
    public ICommand CheckUpdatesCommand { get; }
    public ICommand UpdateActionCommand { get; }
    public ICommand CancelUpdateCommand { get; }
    public ICommand DismissUpdateBannerCommand { get; }

    private void PersistSettings()
    {
        _appSettings = new AppSettings
        {
            IsDarkTheme = _isDarkTheme,
            IsEnglish = _isEnglish,
            StatisticsEnabled = _statisticsEnabled,
            AutoAccept = _autoAccept,
            AutoCheckUpdates = _autoCheckUpdates,
            AutoInstallUpdates = _autoInstallUpdates,
            GitHubToken = _gitHubToken,
            UpdateChannel = "stable",
            LastUpdateCheckUtc = _lastUpdateCheck?.ToString("o"),
        };
        SettingsService.Save(_appSettings);
    }

    private void SetUpdateStatus(string text, string tone)
    {
        _updateStatusText = text;
        _updateStatusTone = tone;
        OnPropertyChanged(nameof(UpdateStatusText));
        OnPropertyChanged(nameof(UpdateStatusBrush));
    }

    private void RaiseUpdateState()
    {
        RaiseAll(nameof(HasAvailableUpdate), nameof(IsUpdateAvailable), nameof(IsUpdateActionVisible), nameof(IsUpdateProgressVisible),
            nameof(IsUpdateChecking), nameof(IsUpdateDownloading), nameof(IsUpdateInstalling), nameof(IsUpdateDownloaded),
            nameof(UpdateStatusText), nameof(UpdateStatusBrush), nameof(UpdateLastCheckedText),
            nameof(UpdateProgressPercent), nameof(UpdateProgressText), nameof(AvailableVersionText),
            nameof(UpdateBannerText), nameof(BannerButtonText), nameof(UpdateActionText), nameof(ShowUpdateBanner),
            nameof(HasUpdateNotes), nameof(CanCheckUpdates), nameof(CanUpdateAction), nameof(CurrentVersionText));
        (CheckUpdatesCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (UpdateActionCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (CancelUpdateCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    private bool NeedsPeriodicUpdateCheck()
    {
        if (_lastUpdateRequestUtc == null && _lastUpdateCheck == null) return true;
        var last = _lastUpdateRequestUtc ?? _lastUpdateCheck!.Value;
        return DateTimeOffset.UtcNow - last >= TimeSpan.FromHours(24);
    }

    private async Task RunStartupUpdateFlowAsync()
    {
        if (_startedAfterUpdate)
            ShowToast($"Обновление установлено: {AppInfo.VersionText}");
        if (!_autoCheckUpdates) return;
        try { await Task.Delay(2500); } catch { return; }
        if (!_isUpdateChecking && !_isUpdateDownloading && !_isUpdateInstalling)
            await CheckUpdatesAsync(false);
    }

    private async Task CheckUpdatesAsync(bool manual)
    {
        if (!CanCheckUpdates) return;
        IsUpdateChecking = true;
        _lastUpdateRequestUtc = DateTimeOffset.UtcNow;
        if (manual) SetUpdateStatus("Проверка обновлений…", "info");
        RaiseUpdateState();
        UpdateCheckResult result;
        try
        {
            string token = _gitHubToken;
            result = await Task.Run(() => _updateService.CheckForUpdatesAsync(AppInfo.Version, token));
        }
        catch (Exception ex)
        {
            result = new UpdateCheckResult
            {
                Success = false,
                StatusMessage = "Ошибка проверки обновлений: " + ShortErrorMessage(ex.Message),
                CheckedAt = DateTimeOffset.UtcNow,
            };
        }
        _lastUpdateCheck = result.CheckedAt;
        if (result.Success && result.HasUpdate && result.Info != null)
        {
            bool sameVersion = _availableUpdate != null &&
                               string.Equals(_availableUpdate.Version, result.Info.Version, StringComparison.OrdinalIgnoreCase);
            _availableUpdate = result.Info;
            if (!sameVersion)
            {
                _isUpdateDownloaded = false;
                _downloadedUpdatePath = "";
                UpdateProgressPercent = 0;
                UpdateProgressText = "";
                _updateBannerDismissed = false;
            }
            UpdateNotes.Clear();
            foreach (var note in UpdateNotesParser.Parse(result.Info.ReleaseNotes))
                UpdateNotes.Add(note);
            SetUpdateStatus(_isUpdateDownloaded
                ? $"Обновление v{result.Info.Version} скачано, SHA-256 проверен"
                : result.StatusMessage, "warn");
            if (manual) ShowToast(result.StatusMessage);
        }
        else if (result.Success)
        {
            _availableUpdate = null;
            _isUpdateDownloaded = false;
            _downloadedUpdatePath = "";
            UpdateProgressPercent = 0;
            UpdateProgressText = "";
            UpdateNotes.Clear();
            SetUpdateStatus(result.StatusMessage, "ok");
            if (manual) ShowToast(result.StatusMessage);
        }
        else
        {
            // При ошибке сети/токена ранее найденное обновление не теряем.
            SetUpdateStatus(result.StatusMessage, "error");
            if (manual) ShowToast(result.StatusMessage, warn: true);
        }
        IsUpdateChecking = false;
        PersistSettings();
        RaiseUpdateState();

        if (_availableUpdate != null && _autoInstallUpdates && CanUpdateAction)
            _ = UpdateActionAsync();
    }

    private void CancelUpdateDownload()
    {
        if (!_isUpdateDownloading) return;
        try { _updateCts?.Cancel(); } catch { }
    }

    private async Task UpdateActionAsync()
    {
        if (!CanUpdateAction || _availableUpdate == null) return;
        var info = _availableUpdate;
        try
        {
            if (!_isUpdateDownloaded || string.IsNullOrEmpty(_downloadedUpdatePath) || !File.Exists(_downloadedUpdatePath))
            {
                IsUpdateDownloading = true;
                UpdateProgressPercent = 0;
                UpdateProgressText = "Подготовка загрузки…";
                SetUpdateStatus($"Загрузка обновления v{info.Version}…", "info");
                _updateCts?.Dispose();
                _updateCts = new CancellationTokenSource();
                var cts = _updateCts;
                RaiseUpdateState();

                var progress = new Progress<UpdateDownloadProgress>(p =>
                {
                    UpdateProgressPercent = p.Percent;
                    UpdateProgressText = FormatDownloadProgress(p);
                    OnPropertyChanged(nameof(UpdateBannerText));
                });
                string token = _gitHubToken;
                var download = await Task.Run(() => _updateService.DownloadUpdateAsync(info, token, progress, cts.Token));
                IsUpdateDownloading = false;
                if (!download.Success)
                {
                    if (download.Canceled || cts.IsCancellationRequested)
                    {
                        SetUpdateStatus("Загрузка обновления отменена", "info");
                    }
                    else
                    {
                        SetUpdateStatus("Не удалось скачать обновление: " + download.Error, "error");
                        ShowToast("Не удалось скачать обновление: " + download.Error, warn: true);
                    }
                    RaiseUpdateState();
                    return;
                }
                _downloadedUpdatePath = download.FilePath;
                IsUpdateDownloaded = true;
                UpdateProgressPercent = 100;
                long size = 0;
                try { size = new FileInfo(download.FilePath).Length; } catch { }
                UpdateProgressText = "SHA-256 проверен · " + FormatBytes(size);
                SetUpdateStatus($"Обновление v{info.Version} скачано, SHA-256 проверен", "ok");
                RaiseUpdateState();
            }

            // Установка и перезапуск.
            IsUpdateInstalling = true;
            SetUpdateStatus("Установка обновления и перезапуск…", "info");
            RaiseUpdateState();
            var install = UpdateInstaller.LaunchApplyUpdate(_downloadedUpdatePath, info.Sha256, info.Version);
            if (!install.Success)
            {
                IsUpdateInstalling = false;
                if (install.PendingSaved)
                {
                    SetUpdateStatus(install.Message, "warn");
                    ShowToast(install.Message, warn: true);
                }
                else
                {
                    SetUpdateStatus("Не удалось установить обновление: " + install.Message, "error");
                    ShowToast("Не удалось установить обновление: " + install.Message, warn: true);
                }
                RaiseUpdateState();
                return;
            }
            SetUpdateStatus("Обновление установлено, перезапуск…", "ok");
            RaiseUpdateState();
            await Task.Delay(350);
            ShutdownForUpdate();
        }
        catch (OperationCanceledException)
        {
            IsUpdateDownloading = false;
            SetUpdateStatus("Загрузка обновления отменена", "info");
            RaiseUpdateState();
        }
        catch (Exception ex)
        {
            IsUpdateDownloading = false;
            IsUpdateInstalling = false;
            SetUpdateStatus("Ошибка обновления: " + ShortErrorMessage(ex.Message), "error");
            ShowToast("Ошибка обновления: " + ShortErrorMessage(ex.Message), warn: true);
            RaiseUpdateState();
        }
    }

    private static void ShutdownForUpdate()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
        else
            Environment.Exit(0);
    }

    private static string FormatDownloadProgress(UpdateDownloadProgress p)
    {
        if (p.TotalBytes > 0)
            return $"{FormatBytes(p.BytesReceived)} из {FormatBytes(p.TotalBytes)} ({p.Percent:0}%)";
        return "Скачано: " + FormatBytes(p.BytesReceived);
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        if (bytes < 1024) return $"{bytes} Б";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} КБ";
        return $"{bytes / (1024.0 * 1024.0):0.0} МБ";
    }

    private static string ShortErrorMessage(string? message)
    {
        string text = (message ?? "").Split('\n', '\r')[0].Trim();
        return text.Length > 220 ? text[..220] + "…" : text;
    }
}
