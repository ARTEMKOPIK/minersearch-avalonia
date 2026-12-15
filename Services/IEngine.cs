namespace MinerSearch.Avalonia.Services;

public enum ScanMode { Quick, Full, Selective }

public enum EngineStageStatus { Pending, Active, Done, Stopped, Skipped }

public sealed record ScanRequest(
    ScanMode Mode,
    IReadOnlyList<string> EnabledStages,
    int Depth,
    string Folder,
    bool ScanOnly,
    bool AllDrives,
    bool RemoveEmptyTasks,
    bool VerboseLog,
    bool AutoAccept = false);

public sealed class EngineProgressEventArgs : EventArgs
{
    public string StageId { get; init; } = "";
    public EngineStageStatus Status { get; init; }
    public double StagePercent { get; init; }
    public double OverallPercent { get; init; }
    public string CurrentItem { get; init; } = "";
    public int StageNumber { get; init; }
    public int StageCount { get; init; }
    public bool IsStageStart { get; init; }
    public bool IsStageEnd { get; init; }
}

public sealed class EngineLogEventArgs : EventArgs
{
    public string Text { get; init; } = "";
    public string Tone { get; init; } = "info";
}

public sealed class EngineCountersEventArgs : EventArgs
{
    public int Found { get; init; }
    public int Neutralized { get; init; }
    public int Suspicious { get; init; }
    public int Skipped { get; init; }
}

public sealed class EngineCompletedEventArgs : EventArgs
{
    public bool Stopped { get; init; }
    public string Error { get; init; } = "";
    public IReadOnlyList<EngineResult> Results { get; init; } = Array.Empty<EngineResult>();
}

/// <summary>
/// Контракт движка проверки. Реализация по умолчанию — <see cref="MinerSearchCoreEngine"/>
/// над реальным ядром MinerSearch (ScanWorkflow, 12 сканеров, анализаторы, обработчики).
/// </summary>
public interface IEngine
{
    bool IsRunning { get; }
    event EventHandler<EngineProgressEventArgs>? ProgressChanged;
    event EventHandler<EngineLogEventArgs>? LogReceived;
    event EventHandler<EngineResult>? ResultDiscovered;
    event EventHandler<EngineCountersEventArgs>? CountersChanged;
    event EventHandler<EngineReviewEventArgs>? ReviewRequested;
    event EventHandler<EngineCompletedEventArgs>? Completed;

    Task StartAsync(ScanRequest request, CancellationToken cancellationToken);
    void SubmitReview(IReadOnlyDictionary<string, string> decisions);
    void Stop();
}
