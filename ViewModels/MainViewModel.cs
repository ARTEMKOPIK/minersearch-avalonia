using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using MinerSearch.Avalonia.Models;
using MinerSearch.Avalonia.Services;

namespace MinerSearch.Avalonia.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly SimulationEngine _engine = new();
    private readonly List<string> _discovered = new();
    private readonly Dictionary<string, string> _reviewed = new();
    private readonly List<ResultVm> _effectiveResults = new();
    private readonly DispatcherTimer _toastTimer;
    private readonly Stopwatch _scanWatch = new();
    private CancellationTokenSource? _scanCts;

    private string _currentPage = "scan";
    private string _filter = "all";
    private bool _isScanRunning;
    private bool _isScanStopped;
    private bool _isReviewActive;
    private bool _hasLastScan = true;
    private bool _rebootDone;
    private bool _isSelectiveOpen;
    private ScanMode _mode = ScanMode.Quick;
    private double _scanProgress;
    private string _currentStageLabel = "";
    private string _currentItem = "";
    private string _elapsedText = "00:24";
    private int _processedCount;
    private double _scanDepth = 8;
    private string _folder = "C:\\Users\\Алексей\\Downloads";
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

    public ObservableCollection<StageOptionVm> StageOptions { get; } = new();
    public ObservableCollection<StageVm> ScanStages { get; } = new();
    public ObservableCollection<LogEntryVm> LogEntries { get; } = new();
    public ObservableCollection<LogEntryVm> LogTail { get; } = new();
    public ObservableCollection<ReviewItemVm> ReviewItems { get; } = new();
    public ObservableCollection<ResultVm> Results { get; } = new();
    public ObservableCollection<QuarantineItemVm> QuarantineItems { get; } = new();

    public IReadOnlyList<string> BulkActionOptions => ReviewItemVm.ActionLabels;

    public MainViewModel()
    {
        Palette.IsDark = true;
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); IsToastVisible = false; };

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
        LogsFolderCommand = new RelayCommand(() => ShowToast("Журналы проверок: C:\\ProgramData\\MinerSearch\\Logs"));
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
        RefreshQuarantineCommand = new RelayCommand(() => ShowToast("Список карантина обновлён"));

        // Engine events
        _engine.ProgressChanged += OnEngineProgress;
        _engine.LogReceived += OnEngineLog;
        _engine.ResultDiscovered += OnEngineDiscovery;
        _engine.Completed += OnEngineCompleted;

        // Selective stage options
        foreach (var s in AppData.Stages)
            StageOptions.Add(new StageOptionVm(s.Id, s.Name, s.Desc, true, OnStageOptionChanged));

        // Initial preloaded completed scan (same demo state as the Aurora prototype)
        foreach (var r in AppData.Results) _discovered.Add(r.Id);
        _reviewed["u1"] = "quarantine";
        _reviewed["u2"] = "skip";
        foreach (var entry in BuildInitialLog()) AppendLogEntry(entry);

        // Quarantine
        foreach (var q in AppData.QuarantineInitial)
            QuarantineItems.Add(new QuarantineItemVm(q, qv => RestoreItems(new[] { qv }), qv => RequestDelete(new[] { qv }), OnQuarantineSelectionChanged));

        UpdateCountersAndResults();
        UpdateQuarantineMeta();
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
        RaiseAll(nameof(ToastBrush), nameof(LogModalBorder), nameof(RebootBannerVisible));
    }

    // ===== Settings / language =====
    public bool IsEnglish
    {
        get => _isEnglish;
        set { if (SetProperty(ref _isEnglish, value)) RaiseAll(nameof(IsRussian), nameof(IsEnglishNoticeVisible)); }
    }
    public bool IsRussian => !_isEnglish;
    public bool IsEnglishNoticeVisible => _isEnglish;
    public ICommand SetRuCommand { get; }
    public ICommand SetEnCommand { get; }

    public bool StatisticsEnabled
    {
        get => _statisticsEnabled;
        set => SetProperty(ref _statisticsEnabled, value);
    }

    public bool AutoAccept
    {
        get => _autoAccept;
        set => SetProperty(ref _autoAccept, value);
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
    public bool IsAnyModalOpen => _isLogModalOpen || _isEulaModalOpen || _isRebootModalOpen || _isDeleteModalOpen;
    public string DeleteModalText { get => _deleteModalText; set => SetProperty(ref _deleteModalText, value); }
    public ICommand CloseModalCommand { get; }
    public ICommand ConfirmRebootCommand { get; }
    public ICommand ConfirmDeleteCommand { get; }
    public string LogFilePath => AppData.LogFile;

    public void CloseModals()
    {
        IsLogModalOpen = false;
        IsEulaModalOpen = false;
        IsRebootModalOpen = false;
        IsDeleteModalOpen = false;
    }

    private void ConfirmReboot()
    {
        _rebootDone = true;
        IsRebootModalOpen = false;
        UpdateCountersAndResults();
        ShowToast("Перезагрузка запланирована: объекты будут удалены при старте системы");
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
            if (IsScanRunning) return "Идёт проверка";
            if (_isReviewActive) return "Требуется решение";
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

    public string ScanHeaderEyebrow => $"{ModeLabel(_mode)} проверка · глубина {CurrentDepthForDisplay()}" + (string.IsNullOrWhiteSpace(Folder) || _mode != ScanMode.Selective ? "" : $" · {Folder}");
    public string ScanRunningTitle => IsScanStopped ? "Проверка остановлена" : "Идёт проверка системы";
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

    public IReadOnlyList<StageVm> Stages => ScanStages;

    // Counters
    public int Found { get; private set; }
    public int Neutralized { get; private set; }
    public int Suspicious { get; private set; }
    public int Skipped { get; private set; }
    public string FoundText => Found.ToString();
    public string NeutralizedText => Neutralized.ToString();
    public string SuspiciousText => Suspicious.ToString();
    public string SkippedText => Skipped.ToString();

    // Health hero
    public double HealthScore { get; private set; }
    public string HealthLabel => _hasLastScan ? Math.Round(HealthScore).ToString("0") : "—";
    public string HealthSub => _hasLastScan ? "из 100" : "нет данных";
    public string HealthCaption => !_hasLastScan ? "Индекс здоровья" : HealthScore >= 80 ? "Хорошее состояние" : "Требует внимания";
    public bool HasLastScan => _hasLastScan;
    public string HeroStatusText => _hasLastScan ? "Последняя проверка завершена" : "Готов к проверке";
    public string HeroTitle => !_hasLastScan ? "Система ещё не проверялась" : HealthScore >= 80 ? "Система под контролем" : "Система требует внимания";
    public string HeroSummary => !_hasLastScan
        ? "Запустите проверку, чтобы оценить состояние системы и получить индекс здоровья."
        : $"Последняя проверка: 15.05.2024 · {ModeLabel(_mode)} режим. Обезврежено {Neutralized} из {Found} найденных объектов.";
    public string LastScanDateText => _hasLastScan ? "15.05.2024 · 09:42" : "ещё не выполнялась";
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
        _scanCts = new CancellationTokenSource();
        _mode = mode;
        _isReviewActive = false;
        _rebootDone = false;
        _discovered.Clear();
        _reviewed.Clear();
        ReviewItems.Clear();
        SelectedBulkAction = ReviewItemVm.Placeholder;
        _filter = "all";
        _processedCount = 0;
        _scanProgress = 0;
        _currentItem = "";
        _currentStageLabel = "";
        _elapsedText = "00:00";
        LogEntries.Clear();
        LogTail.Clear();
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
        RaiseAll(nameof(IsScanPage), nameof(IsResultsPage), nameof(IsQuarantinePage), nameof(IsSettingsPage), nameof(IsAboutPage), nameof(IsReviewPage));
        RaiseAll(nameof(ScanHeaderEyebrow), nameof(ScanRunningTitle), nameof(ScanRunningSubtitle), nameof(CurrentStageLabel), nameof(CurrentItem), nameof(ProcessedText), nameof(ElapsedText));

        // Reset results/counters for a new scan
        _effectiveResults.Clear();
        Results.Clear();
        UpdateCountersAndResults();
        RaiseAll(nameof(FilterAllLabel), nameof(FilterThreatsLabel), nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel), nameof(ResultsSummary), nameof(ResultsEyebrow));

        foreach (var line in new[]
                 {
                     "MinerSearch v" + AppData.Version,
                     "Проверка прав администратора: выполнена",
                     "Загрузка баз сигнатур: 2 148 320 записей",
                     $"Запуск {ModeLabel(mode).ToLowerInvariant()} проверки (глубина {CurrentDepthForDisplay()})",
                 })
            AddLogLine(line);

        var request = new ScanRequest(
            mode,
            enabled,
            CurrentDepthForDisplay(),
            mode == ScanMode.Selective ? _folder : "",
            mode == ScanMode.Selective && _scanOnly,
            mode == ScanMode.Selective && _scanAllDrives,
            mode == ScanMode.Selective && _removeEmptyTasks,
            mode == ScanMode.Selective && _verboseLog);

        _scanWatch.Restart();
        ShowToast($"Запущена {ModeLabel(mode).ToLowerInvariant()} проверка");
        try
        {
            await _engine.StartAsync(request, _scanCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Stop handled via Completed event
        }
    }

    private void StopScan()
    {
        if (!IsScanRunning) return;
        _engine.Stop();
    }

    private void ResetToIdle()
    {
        _isScanStopped = false;
        _isScanRunning = false;
        _hasLastScan = false;
        _discovered.Clear();
        _reviewed.Clear();
        LogEntries.Clear();
        LogTail.Clear();
        ScanStages.Clear();
        _scanProgress = 0;
        _currentItem = "";
        _currentStageLabel = "";
        _elapsedText = "00:00";
        _processedCount = 0;
        _effectiveResults.Clear();
        Results.Clear();
        UpdateCountersAndResults();
        RaiseAll(nameof(IsScanStopped), nameof(IsScanRunning), nameof(IsScanDashboardVisible), nameof(IsScanRunningVisible),
            nameof(HasLastScan), nameof(HeroStatusText), nameof(HeroTitle), nameof(HeroSummary), nameof(HealthLabel), nameof(HealthSub), nameof(HealthCaption),
            nameof(LastScanDateText), nameof(LastScanSummary), nameof(ScanRunningTitle), nameof(ScanRunningSubtitle), nameof(StatusText));
    }

    private void OnEngineProgress(object? sender, EngineProgressEventArgs e)
    {
        var stage = ScanStages.FirstOrDefault(s => s.Id == e.StageId);
        if (stage != null)
        {
            stage.Status = e.Status;
            if (e.Status == EngineStageStatus.Active)
            {
                stage.Progress = e.StagePercent;
                stage.Note = e.CurrentItem;
                CurrentStageLabel = $"{e.StageNumber}/{e.StageCount} · {stage.Name}";
                CurrentItem = e.CurrentItem;
                _processedCount++;
                OnPropertyChanged(nameof(ProcessedText));
            }
            else if (e.Status == EngineStageStatus.Done)
            {
                stage.Progress = 100;
            }
        }
        ScanProgress = e.OverallPercent;
        ElapsedText = FormatElapsed(_scanWatch.Elapsed);
    }

    private void OnEngineLog(object? sender, EngineLogEventArgs e) => AddLogLine(e.Text);

    private void OnEngineDiscovery(object? sender, EngineDiscoveryEventArgs e)
    {
        if (!_discovered.Contains(e.Result.Id)) _discovered.Add(e.Result.Id);
        UpdateCountersAndResults();
        RaiseAll(nameof(FoundText), nameof(NeutralizedText), nameof(SuspiciousText), nameof(SkippedText));
    }

    private void OnEngineCompleted(object? sender, EngineCompletedEventArgs e)
    {
        _scanWatch.Stop();
        ElapsedText = FormatElapsed(_scanWatch.Elapsed);
        IsScanRunning = false;
        if (e.Stopped)
        {
            var active = ScanStages.FirstOrDefault(s => s.Status == EngineStageStatus.Active);
            if (active != null) active.Status = EngineStageStatus.Stopped;
            AddLogLine("[!] Проверка остановлена пользователем");
            IsScanStopped = true;
            UpdateCountersAndResults();
            ShowToast("Проверка остановлена. Найденные объекты сохранены.", warn: true);
            return;
        }

        _scanProgress = 100;
        OnPropertyChanged(nameof(ScanProgress));
        OnPropertyChanged(nameof(ScanProgressPercentText));

        var unknown = _discovered.Select(id => AppData.FindResult(id)).Where(r => r is { Unknown: true }).Select(r => r!).ToList();
        if (unknown.Count > 0 && !_autoAccept)
        {
            ReviewItems.Clear();
            foreach (var def in unknown)
                ReviewItems.Add(new ReviewItemVm(def, OnReviewChoiceChanged));
            _suppressBulk = true;
            SelectedBulkAction = ReviewItemVm.Placeholder;
            _suppressBulk = false;
            _isReviewActive = true;
            AddLogLine($"[!] Неизвестных объектов: {unknown.Count}. Требуется решение пользователя");
            _currentPage = "review";
            RaiseAll(nameof(IsScanPage), nameof(IsResultsPage), nameof(IsQuarantinePage), nameof(IsSettingsPage), nameof(IsAboutPage), nameof(IsReviewPage));
            RaiseAll(nameof(IsReviewActive), nameof(IsReviewLocked), nameof(ReviewCountText), nameof(ReviewNavBadge), nameof(CanApplyReview), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
            (ApplyReviewCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
        else
        {
            if (unknown.Count > 0 && _autoAccept)
                foreach (var def in unknown) _reviewed[def.Id] = def.Recommended;
            AddLogLine($"[i] Проверка завершена. Найдено объектов: {_discovered.Count}");
            _isReviewActive = false;
            _hasLastScan = true;
            UpdateCountersAndResults();
            _currentPage = "results";
            RaiseAll(nameof(IsScanPage), nameof(IsResultsPage), nameof(IsQuarantinePage), nameof(IsSettingsPage), nameof(IsAboutPage), nameof(IsReviewPage));
            RaiseAll(nameof(IsReviewActive), nameof(IsReviewLocked), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
            RaiseAll(nameof(FilterAllLabel), nameof(FilterThreatsLabel), nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel), nameof(ResultsSummary), nameof(ResultsEyebrow));
            (ApplyReviewCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private string FormatElapsed(TimeSpan t)
    {
        int s = Math.Max(0, (int)Math.Floor(t.TotalSeconds));
        return $"{s / 60:00}:{s % 60:00}";
    }

    private void AddLogLine(string text)
    {
        string tone = text.StartsWith("[!!!]") ? "danger"
            : text.StartsWith("[!!]") ? "warn"
            : text.StartsWith("[+]") ? "ok"
            : text.StartsWith("[!") ? "warn"
            : "info";
        AppendLogEntry(new LogEntryVm { Time = DateTime.Now.ToString("HH:mm:ss"), Text = text, Tone = tone });
    }

    private void AppendLogEntry(LogEntryVm entry)
    {
        LogEntries.Add(entry);
        while (LogEntries.Count > 240) LogEntries.RemoveAt(0);
        LogTail.Add(entry);
        while (LogTail.Count > 17) LogTail.RemoveAt(0);
    }

    private List<LogEntryVm> BuildInitialLog()
    {
        var lines = new List<string>
        {
            "MinerSearch v1.5.0.0",
            "Проверка прав администратора: выполнена",
            "Загрузка баз сигнатур: 2 148 320 записей",
            "Запуск быстрой проверки",
        };
        for (int i = 0; i < AppData.Stages.Length; i++)
        {
            var stage = AppData.Stages[i];
            lines.Add($"Этап {i + 1}/{AppData.Stages.Length}: {stage.Name}");
            foreach (var r in AppData.Results.Where(r => r.Stage == stage.Id && !r.Unknown))
                lines.AddRange(r.Log);
        }
        lines.Add("Скан завершён: найдено 9, обезврежено 6, подозрений 2, пропущено 1");

        var result = new List<LogEntryVm>();
        var start = new DateTime(2024, 5, 15, 9, 42, 11);
        for (int i = 0; i < lines.Count; i++)
        {
            string text = lines[i];
            string tone = text.StartsWith("[!!!]") ? "danger"
                : text.StartsWith("[!!]") ? "warn"
                : text.StartsWith("[+]") ? "ok"
                : text.StartsWith("[!") ? "warn"
                : "info";
            result.Add(new LogEntryVm { Time = start.AddSeconds(i * 0.9).ToString("HH:mm:ss"), Text = text, Tone = tone });
        }
        return result;
    }

    // ===== Results & counters =====
    private void UpdateCountersAndResults()
    {
        var effective = new List<ResultVm>();
        foreach (var id in _discovered)
        {
            var def = AppData.FindResult(id);
            if (def == null) continue;
            if (def.Unknown)
            {
                if (_reviewed.TryGetValue(def.Id, out var actionValue))
                {
                    var act = AppData.ReviewActions.FirstOrDefault(a => a.Value == actionValue) ?? AppData.ReviewActions[^1];
                    var actionLabel = actionValue switch
                    {
                        "quarantine" => "В карантине",
                        "delete" => "Удалён",
                        "terminate" => "Процесс завершён",
                        "disable" => "Отключена",
                        _ => "Пропущен",
                    };
                    var vm = new ResultVm(def, actionLabel, act.Outcome);
                    vm.SetRebootDone(_rebootDone);
                    effective.Add(vm);
                }
            }
            else
            {
                var vm = new ResultVm(def, def.Action, def.Outcome);
                vm.SetRebootDone(_rebootDone);
                effective.Add(vm);
            }
        }
        _effectiveResults.Clear();
        _effectiveResults.AddRange(effective);

        Found = _discovered.Count;
        Neutralized = effective.Count(r => r.Outcome == "neutralized");
        Suspicious = effective.Count(r => r.Outcome == "suspicious");
        Skipped = effective.Count(r => r.Outcome == "skipped");
        bool rebootPending = !_rebootDone && effective.Any(r => r.Def.Reboot);
        HealthScore = _hasLastScan ? Math.Max(0, 100 - Skipped * 5 - Suspicious * 3 - (rebootPending ? 3 : 0)) : 0;

        ApplyFilter();
        RaiseAll(nameof(Found), nameof(Neutralized), nameof(Suspicious), nameof(Skipped),
            nameof(FoundText), nameof(NeutralizedText), nameof(SuspiciousText), nameof(SkippedText),
            nameof(HealthScore), nameof(HealthLabel), nameof(HealthSub), nameof(HealthCaption), nameof(HeroTitle), nameof(HeroSummary),
            nameof(HasLastScan), nameof(HeroStatusText), nameof(LastScanDateText), nameof(LastScanSummary),
            nameof(HasRebootPending), nameof(ShowRebootBanner), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush),
            nameof(ResultsSummary), nameof(ResultsEyebrow), nameof(HasResults), nameof(ShowResultsEmpty), nameof(ResultsEmptyTitle), nameof(ResultsEmptyText),
            nameof(FilterAllLabel), nameof(FilterThreatsLabel), nameof(FilterSuspiciousLabel), nameof(FilterSkippedLabel), nameof(ResultCountText),
            nameof(ShowStoppedBanner));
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
            nameof(ResultCountText), nameof(ShowResultsEmpty), nameof(HasResults), nameof(ShowNoFilteredResults));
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
    public string ResultsEmptyTitle => _hasLastScan ? "Вредоносных и подозрительных объектов не найдено" : "Проверка ещё не запускалась";
    public string ResultsEmptyText => _hasLastScan
        ? "Система выглядит чистой. При желании запустите полную проверку с глубоким сканированием дисков."
        : "Запустите быструю или полную проверку, чтобы увидеть здесь список найденных объектов.";
    public string ResultsEyebrow => _hasLastScan ? $"Последняя проверка · {ModeLabel(_mode)} · 15.05.2024 09:42" : "Проверка ещё не выполнялась";
    public string ResultsSummary => _effectiveResults.Count == 0
        ? "Объектов не найдено."
        : $"Найдено {Found} объектов: {Neutralized} обезврежено, {Suspicious} подозрительных, {Skipped} пропущено.";
    public bool HasRebootPending => !_rebootDone && _effectiveResults.Any(r => r.Def.Reboot);
    public bool ShowRebootBanner => HasRebootPending;
    public bool ShowStoppedBanner => IsScanStopped && IsResultsPage;
    public bool RebootBannerVisible => HasRebootPending;
    public ICommand RequestRebootCommand { get; }

    // ===== Review =====
    public ObservableCollection<ReviewItemVm> ReviewList => ReviewItems;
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
        var defs = ReviewItems.Select(r => r.Def).ToList();
        if (defs.Count == 0) return;
        var decisions = new Dictionary<string, string>();
        if (kind == "recommended")
        {
            foreach (var d in defs) decisions[d.Id] = d.Recommended;
        }
        else if (kind == "skipall")
        {
            foreach (var d in defs) decisions[d.Id] = "skip";
        }
        else
        {
            if (!CanApplyReview) { ShowToast("Выберите действие для каждого объекта", warn: true); return; }
            foreach (var item in ReviewItems) decisions[item.Id] = item.SelectedActionValue;
        }
        foreach (var kv in decisions) _reviewed[kv.Key] = kv.Value;
        _isReviewActive = false;
        ReviewItems.Clear();
        _suppressBulk = true;
        SelectedBulkAction = ReviewItemVm.Placeholder;
        _suppressBulk = false;
        AddLogLine($"[+] Решения по неизвестным объектам применены ({defs.Count})");
        _hasLastScan = true;
        UpdateCountersAndResults();
        _currentPage = "results";
        RaiseAll(nameof(IsScanPage), nameof(IsResultsPage), nameof(IsQuarantinePage), nameof(IsSettingsPage), nameof(IsAboutPage), nameof(IsReviewPage));
        RaiseAll(nameof(IsReviewActive), nameof(IsReviewLocked), nameof(ReviewNavBadge), nameof(StatusText), nameof(StatusIsWarn), nameof(NavStatusBrush));
        (ApplyReviewCommand as RelayCommand)?.RaiseCanExecuteChanged();
        if (kind == "recommended") ShowToast("Применены рекомендуемые действия");
        else if (kind == "skipall") ShowToast("Все неизвестные объекты пропущены");
        else ShowToast("Выбранные действия применены");
    }

    // ===== Quarantine =====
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
        foreach (var q in list)
        {
            QuarantineItems.Remove(q);
            q.IsSelected = false;
        }
        UpdateQuarantineMeta();
        if (list.Count == 1) ShowToast($"Объект восстановлен: {list[0].Title}");
        else ShowToast($"Восстановлено объектов: {list.Count}");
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
            ? $"Выбран 1 объект. Удалённые из карантина объекты восстановить не получится."
            : $"Выбрано объектов: {list.Count}. Удалённые из карантина объекты восстановить не получится.";
        IsDeleteModalOpen = true;
    }

    private void ConfirmDelete()
    {
        var removed = QuarantineItems.Where(q => _pendingDeleteIds.Contains(q.Id)).ToList();
        foreach (var q in removed) QuarantineItems.Remove(q);
        _pendingDeleteIds.Clear();
        IsDeleteModalOpen = false;
        UpdateQuarantineMeta();
        ShowToast(removed.Count == 1 ? "Объект удалён из карантина безвозвратно" : $"Удалено объектов из карантина: {removed.Count}");
    }

    // ===== About =====
    public string Version => AppData.Version;
    public string DeviceId => AppData.DeviceId;
}
