using System.Security.Cryptography;
using Avalonia.Threading;
using MinerSearch.Avalonia.Models;
using MSearch;
using MSearch.Core;
using MSearch.Core.Managers;
using MSearch.Core.ThreatDecisions;
using MSearch.Core.ThreatObjects;
using CoreScanMode = MSearch.Core.ScanMode;
using CoreScanRequest = MSearch.Core.ScanRequest;
using CoreScanResult = MSearch.ScanResult;
using CoreScanWorkflow = MSearch.Core.ScanWorkflow;
using CoreScanStage = MSearch.Core.ScanStage;
using CoreThreatDecision = MSearch.Core.ThreatDecisions.ThreatDecision;

namespace MinerSearch.Avalonia.Services;

/// <summary>
/// Реальный движок проверки поверх ядра MinerSearch:
/// <see cref="MSearch.Core.ScanWorkflow"/> + 12 сканеров + анализаторы + обработчики лечения.
/// События ядра транслируются в контракт <see cref="IEngine"/>.
/// </summary>
public sealed class MinerSearchCoreEngine : IEngine
{
    private readonly object _trackLock = new();
    private readonly object _stateLock = new();
    private CancellationTokenSource? _cts;
    private volatile bool _isRunning;
    private volatile bool _stopRequested;
    private volatile bool _environmentPrepared;
    private ScanRequest? _request;

    private HashSet<string> _enabledStages = new();
    private int _stageCount;
    private string? _activeStage;
    private double _activeStagePercent;
    private int _completedStages;
    private double _overall;
    private readonly Dictionary<string, EngineStageStatus> _stageStatus = new();
    private DateTime _lastProgressPost = DateTime.MinValue;

    private List<CoreThreatDecision>? _pendingReviewDecisions;
    private Dictionary<string, CoreThreatDecision>? _reviewKeyMap;
    private Dictionary<string, string>? _reviewDecisions;
    private readonly ManualResetEventSlim _reviewEvent = new(false);
    private readonly Dictionary<string, string> _shaCache = new(StringComparer.OrdinalIgnoreCase);

    public bool IsRunning => _isRunning;

    public event EventHandler<EngineProgressEventArgs>? ProgressChanged;
    public event EventHandler<EngineLogEventArgs>? LogReceived;
    public event EventHandler<EngineResult>? ResultDiscovered;
    public event EventHandler<EngineCountersEventArgs>? CountersChanged;
    public event EventHandler<EngineReviewEventArgs>? ReviewRequested;
    public event EventHandler<EngineCompletedEventArgs>? Completed;

    public MinerSearchCoreEngine()
    {
        try
        {
            AppConfig.GetInstance.ActiveLanguage = "RU";
            Logger.InitLogger(false);
        }
        catch { }
    }

    public Task StartAsync(ScanRequest request, CancellationToken cancellationToken)
    {
        CancellationTokenSource cts;
        lock (_stateLock)
        {
            if (_isRunning) return Task.CompletedTask;
            _isRunning = true;
            _stopRequested = false;
            _request = request;
            _cts?.Dispose();
            cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _cts = cts;
            InitializeTracking(request);
        }
        var token = cts.Token;
        return Task.Run(() => RunCore(request, cts, token));
    }

    public void SubmitReview(IReadOnlyDictionary<string, string> decisions)
    {
        _reviewDecisions = new Dictionary<string, string>(decisions, StringComparer.OrdinalIgnoreCase);
        _reviewEvent.Set();
    }

    public void Stop()
    {
        _stopRequested = true;
        CancellationTokenSource? cts;
        lock (_stateLock) { cts = _cts; }
        try { cts?.Cancel(); } catch { }
        _reviewEvent.Set();
    }

    private void RunCore(ScanRequest request, CancellationTokenSource localCts, CancellationToken token)
    {
        bool completed = false;
        try
        {
            if (!_environmentPrepared)
            {
                // RestoreSignatures в ядре идемпотентен, поэтому безопасно повторить
                // подготовку при следующем скане, если предыдущая попытка не удалась.
                try
                {
                    ScanFactory.PrepareEnvironment(LaunchOptions.GetInstance);
                    _environmentPrepared = true;
                }
                catch (Exception ex)
                {
                    PostLog("[!] Подготовка окружения: " + ShortError(ex), "warn");
                }
            }

            var coreRequest = BuildCoreRequest(request);
            var infrastructure = ScanFactory.CreateInfrastructure();
            var interaction = new CoreInteraction(this);
            var workflow = new CoreScanWorkflow(infrastructure, coreRequest, interaction);

            EventHandler<ScanCompletedEventArgs> completedHandler = (s, e) =>
            {
                completed = true;
                OnCoreWorkflowCompleted(s, e);
            };

            workflow.StageChanged += OnStageChanged;
            workflow.ItemProgress += OnItemProgress;
            workflow.CountersChanged += OnCoreCountersChanged;
            workflow.Completed += completedHandler;
            infrastructure.ThreatManager.DecisionDetected += OnDecisionDetected;
            Logger.LogLineWritten += OnLogLineWritten;

            try
            {
                workflow.Run(token);
            }
            finally
            {
                Logger.LogLineWritten -= OnLogLineWritten;
                infrastructure.ThreatManager.DecisionDetected -= OnDecisionDetected;
                workflow.StageChanged -= OnStageChanged;
                workflow.ItemProgress -= OnItemProgress;
                workflow.CountersChanged -= OnCoreCountersChanged;
                workflow.Completed -= completedHandler;
            }

            if (!completed)
            {
                EmitCompleted(token.IsCancellationRequested, new List<EngineResult>());
            }
        }
        catch (OperationCanceledException)
        {
            if (!completed) EmitCompleted(true, new List<EngineResult>());
        }
        catch (Exception ex)
        {
            string error = "Ошибка сканирования: " + ShortError(ex);
            PostLog("[x] " + error, "danger");
            if (!completed) EmitCompleted(token.IsCancellationRequested || _stopRequested, new List<EngineResult>(), error);
        }
        finally
        {
            lock (_stateLock)
            {
                if (ReferenceEquals(_cts, localCts))
                {
                    _isRunning = false;
                    _request = null;
                    _cts = null;
                }
            }
            try { localCts.Dispose(); } catch { }
        }
    }

    private CoreScanRequest BuildCoreRequest(ScanRequest request)
    {
        bool Has(string id) => request.EnabledStages.Contains(id, StringComparer.OrdinalIgnoreCase);
        var mode = request.Mode switch
        {
            Services.ScanMode.Full => CoreScanMode.Full,
            Services.ScanMode.Selective => CoreScanMode.Selective,
            _ => CoreScanMode.Quick,
        };
        return new CoreScanRequest
        {
            Mode = mode,
            ScanRootkits = Has("rootkits"),
            ScanProcesses = Has("processes"),
            ScanRegistry = Has("registry"),
            ScanServices = Has("services"),
            ScanTasks = Has("tasks"),
            ScanFirewall = Has("firewall"),
            ScanHosts = Has("hosts"),
            ScanUserProfiles = Has("users"),
            ScanWmi = Has("wmi"),
            ScanSignatures = Has("signatures"),
            ScanFileSystem = Has("fs"),
            ScanShellStartup = Has("shell"),
            FullScan = request.Mode == Services.ScanMode.Full || request.AllDrives,
            MaxDepth = Math.Clamp(request.Depth, 1, 16),
            SelectedPath = string.IsNullOrWhiteSpace(request.Folder) ? null : request.Folder,
            ScanOnly = request.ScanOnly,
            RemoveEmptyTasks = request.RemoveEmptyTasks,
            Verbose = request.VerboseLog,
            AutoAcceptUnknown = request.AutoAccept,
        };
    }

    // ===== Interaction (review / auto-accept) =====
    private sealed class CoreInteraction : IScanInteraction
    {
        private readonly MinerSearchCoreEngine _owner;
        public CoreInteraction(MinerSearchCoreEngine owner) { _owner = owner; }

        public bool ConfirmAutoAcceptUnknown() => _owner._request?.AutoAccept == true;

        public void ShowThreatReview(List<CoreThreatDecision> decisions) => _owner.HandleThreatReview(decisions);

        public void WaitBeforeCleanup() { }
    }

    private void HandleThreatReview(List<CoreThreatDecision> decisions)
    {
        var items = new List<EngineReviewItem>();
        var keyMap = new Dictionary<string, CoreThreatDecision>();
        for (int i = 0; i < decisions.Count; i++)
        {
            var d = decisions[i];
            if (d?.Target == null) continue;
            string key = "review-" + i;
            string path = SafeDescription(d);
            string className;
            try
            {
                className = new CoreScanResult(d.ObjectType, path, d.ActionType, d.Note, d.Target.Id, d.Target.Kind).Class;
            }
            catch { className = d.Target.Kind.ToString(); }
            string reason = !string.IsNullOrWhiteSpace(d.Note)
                ? d.Note
                : "Объект неизвестного типа. Требуется решение пользователя.";
            keyMap[key] = d;
            items.Add(new EngineReviewItem
            {
                Id = key,
                Path = path,
                ClassName = className,
                Reason = reason,
                Sha = TryComputeSha(d.Target is FileThreatObject f ? f.FilePath : path),
                Recommended = MapRecommendedAction(d),
            });
        }

        _pendingReviewDecisions = decisions;
        _reviewKeyMap = keyMap;
        _reviewDecisions = null;
        _reviewEvent.Reset();

        PostUi(() => ReviewRequested?.Invoke(this, new EngineReviewEventArgs { Items = items }));

        while (true)
        {
            if (_cts?.IsCancellationRequested == true)
                throw new OperationCanceledException();
            if (_reviewEvent.Wait(100))
            {
                if (_cts?.IsCancellationRequested == true)
                    throw new OperationCanceledException();
                if (_reviewDecisions != null) break;
            }
        }

        var chosen = _reviewDecisions;
        foreach (var kv in keyMap)
        {
            string value = chosen != null && chosen.TryGetValue(kv.Key, out var v) ? v : "skip";
            kv.Value.UserOverrideAction = MapUserAction(value);
        }

        _pendingReviewDecisions = null;
        _reviewKeyMap = null;
        _reviewDecisions = null;
        _reviewEvent.Reset();
    }

    private static string SafeDescription(CoreThreatDecision d)
    {
        try { return CleanManager.GetDescription(d) ?? ""; }
        catch { return d.Target?.Id ?? ""; }
    }

    private static string MapRecommendedAction(CoreThreatDecision d)
    {
        var kind = d.Target?.Kind ?? ThreatObjectKind.Other;
        return d.ActionType switch
        {
            MSearch.ScanActionType.Quarantine => "quarantine",
            MSearch.ScanActionType.Deleted => "delete",
            MSearch.ScanActionType.Terminated => "terminate",
            MSearch.ScanActionType.Disabled => "disable",
            MSearch.ScanActionType.Skipped => "skip",
            MSearch.ScanActionType.Cured => kind == ThreatObjectKind.RegistryObject || kind == ThreatObjectKind.Hosts ? "delete" : "delete",
            _ => kind == ThreatObjectKind.Process ? "terminate" : kind == ThreatObjectKind.Service ? "disable" : "delete",
        };
    }

    private static ScanActionTypeUserSelected MapUserAction(string value) => value switch
    {
        "quarantine" => ScanActionTypeUserSelected.Quarantine,
        "delete" => ScanActionTypeUserSelected.Delete,
        "terminate" => ScanActionTypeUserSelected.Terminate,
        "disable" => ScanActionTypeUserSelected.Disable,
        _ => ScanActionTypeUserSelected.Skip,
    };

    // ===== Core events =====
    private void OnLogLineWritten(string text, ConsoleColor color)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string tone = text.Contains("[!!!]") ? "danger"
            : text.Contains("[!!]") || text.Contains("[!]") || text.Contains("[x]") ? "warn"
            : text.Contains("[+]") ? "ok"
            : color == ConsoleColor.Red || color == ConsoleColor.DarkRed ? "danger"
            : color == ConsoleColor.Yellow || color == ConsoleColor.DarkYellow || color == ConsoleColor.Magenta ? "warn"
            : color == ConsoleColor.Green || color == ConsoleColor.DarkGreen ? "ok"
            : "info";
        string clean = text.Trim();
        if (clean.Length == 0) return;
        PostUi(() => LogReceived?.Invoke(this, new EngineLogEventArgs { Text = clean, Tone = tone }));
    }

    private void OnDecisionDetected(CoreThreatDecision decision)
    {
        if (decision?.Target == null) return;
        var handler = ResultDiscovered;
        if (handler == null) return;
        try
        {
            var mapped = MapResult(decision);
            PostUi(() => handler(this, mapped));
        }
        catch { }
    }

    private void OnCoreCountersChanged(object? sender, ScanCountersEventArgs e)
    {
        var args = new EngineCountersEventArgs
        {
            Found = e.Found,
            Neutralized = e.Neutralized,
            Suspicious = e.Suspicious,
            Skipped = e.Skipped,
        };
        PostUi(() => CountersChanged?.Invoke(this, args));
    }

    private void OnCoreWorkflowCompleted(object? sender, ScanCompletedEventArgs e)
    {
        var results = new List<EngineResult>();
        try
        {
            var list = e.Result?.Results;
            if (list != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in list)
                {
                    if (r == null) continue;
                    var mapped = MapScanResult(r);
                    if (!seen.Add(mapped.Id))
                    {
                        seen.Remove(mapped.Id);
                        mapped.Id = mapped.Id + "#" + results.Count;
                        seen.Add(mapped.Id);
                    }
                    results.Add(mapped);
                }
            }
        }
        catch (Exception ex)
        {
            PostLog("[!] Не удалось преобразовать часть результатов: " + ex.Message, "warn");
        }
        EmitCompleted(e.Result?.Canceled == true, results);
    }

    private void EmitCompleted(bool stopped, List<EngineResult> results, string error = "")
    {
        if (stopped)
        {
            CompleteActiveStage(EngineStageStatus.Stopped);
        }
        else
        {
            // Все включённые этапы, оставшиеся в ожидании, помечаем завершёнными.
            var remaining = _enabledStages.Where(id => !_stageStatus.TryGetValue(id, out var st) || st != EngineStageStatus.Done).ToList();
            foreach (var id in remaining)
            {
                var status = _stageStatus.TryGetValue(id, out var st) && st == EngineStageStatus.Active
                    ? EngineStageStatus.Done
                    : EngineStageStatus.Done;
                _stageStatus[id] = status;
                if (_activeStage == id) { _activeStage = null; _completedStages++; }
                PostUi(() => ProgressChanged?.Invoke(this, new EngineProgressEventArgs
                {
                    StageId = id,
                    Status = EngineStageStatus.Done,
                    StagePercent = 100,
                    OverallPercent = 100,
                    CurrentItem = "",
                    StageNumber = StageNumber(id),
                    StageCount = _stageCount,
                    IsStageEnd = true,
                }));
            }
            _overall = 100;
        }

        // Разрешаем запускать новый скан сразу после получения события Completed в UI.
        _isRunning = false;
        var completed = new EngineCompletedEventArgs { Stopped = stopped, Error = error ?? "", Results = results };
        PostUi(() => Completed?.Invoke(this, completed));
    }

    // ===== ScanWorkflow -> IEngine progress =====
    private void InitializeTracking(ScanRequest request)
    {
        lock (_trackLock)
        {
            _enabledStages = new HashSet<string>(request.EnabledStages, StringComparer.OrdinalIgnoreCase);
            _stageCount = _enabledStages.Count;
            _stageStatus.Clear();
            _activeStage = null;
            _activeStagePercent = 0;
            _completedStages = 0;
            _overall = 0;
            _lastProgressPost = DateTime.MinValue;
        }
    }

    private int StageNumber(string id)
    {
        int idx = Array.FindIndex(AppData.Stages, s => s.Id == id);
        return idx >= 0 ? idx + 1 : 1;
    }

    private void ActivateStage(string id)
    {
        if (!_enabledStages.Contains(id)) return;
        lock (_trackLock)
        {
            if (_activeStage == id) return;
            if (_stageStatus.TryGetValue(id, out var existing) && existing == EngineStageStatus.Done) return;
            if (_activeStage != null)
            {
                string prev = _activeStage;
                _stageStatus[prev] = EngineStageStatus.Done;
                _completedStages++;
                _activeStagePercent = 0;
                double prevOverall = _stageCount > 0 ? Math.Min(100, _completedStages * 100.0 / _stageCount) : 100;
                _overall = prevOverall;
                PostUi(() => ProgressChanged?.Invoke(this, new EngineProgressEventArgs
                {
                    StageId = prev,
                    Status = EngineStageStatus.Done,
                    StagePercent = 100,
                    OverallPercent = prevOverall,
                    CurrentItem = "",
                    StageNumber = StageNumber(prev),
                    StageCount = _stageCount,
                    IsStageEnd = true,
                }));
            }
            _activeStage = id;
            _activeStagePercent = 0;
            _stageStatus[id] = EngineStageStatus.Active;
            double overall = _stageCount > 0 ? _completedStages * 100.0 / _stageCount : 0;
            _overall = overall;
            PostUi(() => ProgressChanged?.Invoke(this, new EngineProgressEventArgs
            {
                StageId = id,
                Status = EngineStageStatus.Active,
                StagePercent = 0,
                OverallPercent = overall,
                CurrentItem = "",
                StageNumber = StageNumber(id),
                StageCount = _stageCount,
                IsStageStart = true,
            }));
        }
    }

    private void CompleteActiveStage(EngineStageStatus finalStatus)
    {
        lock (_trackLock)
        {
            if (_activeStage == null) return;
            string prev = _activeStage;
            _stageStatus[prev] = finalStatus;
            if (finalStatus == EngineStageStatus.Done) _completedStages++;
            double overall = _stageCount > 0 ? Math.Min(100, _completedStages * 100.0 / _stageCount) : 100;
            _overall = overall;
            double pct = _activeStagePercent;
            _activeStage = null;
            _activeStagePercent = 0;
            PostUi(() => ProgressChanged?.Invoke(this, new EngineProgressEventArgs
            {
                StageId = prev,
                Status = finalStatus,
                StagePercent = finalStatus == EngineStageStatus.Done ? 100 : pct,
                OverallPercent = overall,
                CurrentItem = "",
                StageNumber = StageNumber(prev),
                StageCount = _stageCount,
                IsStageEnd = true,
            }));
        }
    }

    private static string MapScannerToStage(string scannerId)
    {
        return scannerId switch
        {
            "RootkitScanner" => "rootkits",
            "ProcessScanner" => "processes",
            "RegistryScanner" => "registry",
            "ServiceScanner" => "services",
            "TaskScanner" => "tasks",
            "FirewallScanner" => "firewall",
            "HostsThreatScanner" => "hosts",
            "UserProfileScanner" => "users",
            "WmiScanner" => "wmi",
            "SignatureScanner" => "signatures",
            "FileSystemThreatScanner" => "fs",
            "ShellStartupScanner" => "shell",
            _ => "",
        };
    }

    private void OnStageChanged(object? sender, ScanStageEventArgs e)
    {
        string id = "";
        switch (e.Stage)
        {
            case CoreScanStage.Rootkit:
                id = "rootkits";
                break;
            case CoreScanStage.Processes:
                id = "processes";
                break;
            case CoreScanStage.General:
                if (!string.IsNullOrEmpty(e.ScannerId)) id = MapScannerToStage(e.ScannerId);
                break;
            case CoreScanStage.Signatures:
                id = "signatures";
                break;
            case CoreScanStage.Cleanup:
            case CoreScanStage.Review:
                if (e.Stage == CoreScanStage.Cleanup) CompleteActiveStage(EngineStageStatus.Done);
                break;
        }
        if (!string.IsNullOrEmpty(id)) ActivateStage(id);
    }

    private void OnItemProgress(object? sender, ScanProgressEventArgs e)
    {
        if (string.IsNullOrEmpty(e.CurrentItem) && e.Total <= 0) return;
        string stageId;
        double stagePct;
        double overall;
        lock (_trackLock)
        {
            stageId = _activeStage ?? "";
            if (string.IsNullOrEmpty(stageId)) return;
            double p = _activeStagePercent;
            p = Math.Min(92, p + Math.Max(1.0, (92 - p) * 0.04));
            _activeStagePercent = p;
            stagePct = p;
            if (e.Total > 0 && e.Done > 0)
            {
                overall = Math.Max(_overall, 92 + 8.0 * Math.Min(1.0, (double)e.Done / e.Total));
            }
            else
            {
                overall = _stageCount > 0 ? Math.Min(99, (_completedStages + p / 100.0) * 100.0 / _stageCount) : 0;
            }
            _overall = overall;
        }
        var now = DateTime.UtcNow;
        if ((now - _lastProgressPost).TotalMilliseconds < 45 && e.Total <= 0) return;
        _lastProgressPost = now;
        var args = new EngineProgressEventArgs
        {
            StageId = stageId,
            Status = EngineStageStatus.Active,
            StagePercent = stagePct,
            OverallPercent = overall,
            CurrentItem = e.CurrentItem ?? "",
            StageNumber = StageNumber(stageId),
            StageCount = _stageCount,
        };
        PostUi(() => ProgressChanged?.Invoke(this, args));
    }

    // ===== Results mapping =====
    private EngineResult MapScanResult(CoreScanResult r)
    {
        string severity = r.RawType switch
        {
            ScanObjectType.Malware => "critical",
            ScanObjectType.Infected => "high",
            ScanObjectType.Unsafe => "high",
            ScanObjectType.Rootkit => "high",
            ScanObjectType.Suspicious => "medium",
            _ => "unknown",
        };

        string outcome;
        if (r.RawType == ScanObjectType.Suspicious) outcome = "suspicious";
        else if (r.RawAction is ScanActionType.Cured or ScanActionType.Deleted or ScanActionType.Quarantine
                 or ScanActionType.Terminated or ScanActionType.Disabled or ScanActionType.RebootPending
                 or ScanActionType.LockedByAntivirus) outcome = "neutralized";
        else outcome = "skipped";

        bool reboot = r.RawAction == ScanActionType.RebootPending;
        string path = r.Path ?? "";
        return new EngineResult
        {
            Id = !string.IsNullOrEmpty(r.ThreatObjectId) ? r.ThreatObjectId : $"{r.RawClass}|{path}",
            Type = r.Type ?? "",
            Severity = severity,
            Stage = MapKindToStage(r.RawClass),
            Path = path,
            ClassName = r.Class ?? "",
            Action = r.Action ?? "",
            Outcome = outcome,
            Note = r.Note ?? "",
            Sha = TryComputeSha(path),
            Reboot = reboot,
            Unknown = r.RawType == ScanObjectType.Unknown,
        };
    }

    private EngineResult MapResult(CoreThreatDecision decision)
    {
        string path = SafeDescription(decision);
        var sr = new CoreScanResult(decision.ObjectType, path, decision.ActionType, decision.Note, decision.Target?.Id, decision.Target?.Kind ?? default);
        var res = MapScanResult(sr);
        res.Id = !string.IsNullOrEmpty(decision.Target?.Id) ? decision.Target.Id : res.Id;
        res.Unknown = decision.ObjectType == ScanObjectType.Unknown;
        return res;
    }

    private static string MapKindToStage(ThreatObjectKind kind) => kind switch
    {
        ThreatObjectKind.Process => "processes",
        ThreatObjectKind.RegistryObject => "registry",
        ThreatObjectKind.Service => "services",
        ThreatObjectKind.ScheduledTask => "tasks",
        ThreatObjectKind.FirewallRule => "firewall",
        ThreatObjectKind.Hosts => "hosts",
        ThreatObjectKind.UserProfile => "users",
        ThreatObjectKind.WmiSubscription => "wmi",
        ThreatObjectKind.File => "fs",
        ThreatObjectKind.Directory => "fs",
        ThreatObjectKind.ShellStartupFile => "shell",
        _ => "rootkits",
    };

    private string TryComputeSha(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        if (_shaCache.TryGetValue(path, out var cached)) return cached;
        string sha = "";
        try
        {
            if (File.Exists(path))
            {
                var info = new FileInfo(path);
                if (info.Length <= 64L * 1024 * 1024)
                {
                    using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    sha = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                }
            }
        }
        catch { }
        if (path.Length < 512) _shaCache[path] = sha;
        return sha;
    }

    private static string ShortError(Exception ex)
    {
        string message = (ex.Message ?? "").Split('\n', '\r')[0].Trim();
        if (message.Length > 240) message = message[..240] + "…";
        if (ex is DllNotFoundException || ex is System.ComponentModel.Win32Exception || message.Contains("user32.dll") || message.Contains("advapi32.dll"))
            return "недоступны системные API Windows (" + message + ")";
        return string.IsNullOrEmpty(message) ? ex.GetType().Name : message;
    }

    private void PostUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

    private void PostLog(string text, string tone)
    {
        PostUi(() => LogReceived?.Invoke(this, new EngineLogEventArgs { Text = text, Tone = tone }));
    }

    // ===== Quarantine facade =====
    public IReadOnlyList<EngineQuarantineItem> GetQuarantineItems()
    {
        var result = new List<EngineQuarantineItem>();
        try
        {
            foreach (var item in QuarantineManager.List())
            {
                if (item == null) continue;
                string kind = item.ItemType switch
                {
                    QuarantineItemType.Task => "Задача",
                    QuarantineItemType.Service => "Служба",
                    QuarantineItemType.Registry => "Реестр",
                    _ => "Файл",
                };
                string path = item.OriginalPath ?? "";
                string title = path.TrimEnd('\\', '/');
                int sep = title.LastIndexOfAny(new[] { '\\', '/' });
                if (sep >= 0 && sep < title.Length - 1) title = title[(sep + 1)..];
                result.Add(new EngineQuarantineItem
                {
                    Id = item.FileHash ?? "",
                    Kind = kind,
                    Title = string.IsNullOrEmpty(title) ? path : title,
                    Path = path,
                    Size = string.IsNullOrEmpty(item.FileSize) ? "—" : item.FileSize,
                    Date = string.IsNullOrEmpty(item.QuarantinedAt) ? "—" : item.QuarantinedAt,
                    Threat = "В карантине",
                });
            }
        }
        catch { }
        return result;
    }

    public bool RestoreQuarantineItem(EngineQuarantineItem item, out string error)
    {
        error = "";
        try
        {
            bool ok;
            if (item.Kind == "Файл")
            {
                string targetPath = ResolveFileNameCollision(item.Path, item.Id);
                ok = QuarantineManager.RestoreFile(item.Id, targetPath);
            }
            else
            {
                ok = item.Kind switch
                {
                    "Задача" => QuarantineManager.RestoreTask(item.Id),
                    "Служба" => QuarantineManager.RestoreService(item.Id),
                    "Реестр" => QuarantineManager.RestoreRegistry(item.Id),
                    _ => QuarantineManager.RestoreFile(item.Id, item.Path),
                };
            }
            if (!ok) error = "Не удалось восстановить объект";
            return ok;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Не перезаписывает существующий файл с другим содержимым: подбирает свободное имя
    /// (поведение оригинальной QuarantinePage.ResolveFileNameCollision).
    /// </summary>
    private static string ResolveFileNameCollision(string targetPath, string quarantineHash)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(targetPath) || !File.Exists(targetPath))
                return targetPath;

            using (var md5 = MD5.Create())
            using (var stream = File.OpenRead(targetPath))
            {
                byte[] hash = md5.ComputeHash(stream);
                string existingHash = Convert.ToHexString(hash).ToLowerInvariant();
                if (string.Equals(existingHash, quarantineHash, StringComparison.OrdinalIgnoreCase))
                    return targetPath;
            }

            string directory = Path.GetDirectoryName(targetPath) ?? "";
            string fileName = Path.GetFileNameWithoutExtension(targetPath);
            string extension = Path.GetExtension(targetPath);
            string collisionPath = Path.Combine(directory, fileName + "_" + quarantineHash + extension);
            int counter = 1;
            while (File.Exists(collisionPath))
            {
                collisionPath = Path.Combine(directory, fileName + "_" + quarantineHash + "_" + counter + extension);
                counter++;
            }
            return collisionPath;
        }
        catch
        {
            return targetPath;
        }
    }

    public bool DeleteQuarantineItem(EngineQuarantineItem item, out string error)
    {
        error = "";
        try
        {
            bool ok = QuarantineManager.Delete(item.Id);
            if (!ok) error = "Не удалось удалить объект из карантина";
            return ok;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public string LogFilePath => Logger.LogFilePath ?? "";

    public string LogsFolder => Logger.LogsFolder ?? "";
}
