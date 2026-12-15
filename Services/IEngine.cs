using MinerSearch.Avalonia.Models;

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
    bool VerboseLog);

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

public sealed class EngineDiscoveryEventArgs : EventArgs
{
    public ResultDef Result { get; init; } = null!;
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
    public IReadOnlyList<string> DiscoveredIds { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Контракт движка проверки. В прототипе реализован <see cref="SimulationEngine"/>.
/// Для подключения реального ядра MinerSearch достаточно адаптера над ScanWorkflow
/// (Core/ScanWorkflow.cs), транслирующего ScanStageEventArgs / ScanProgressEventArgs /
/// ScanCountersEventArgs / ScanCompletedEventArgs в эти события.
/// </summary>
public interface IEngine
{
    bool IsRunning { get; }
    event EventHandler<EngineProgressEventArgs>? ProgressChanged;
    event EventHandler<EngineLogEventArgs>? LogReceived;
    event EventHandler<EngineDiscoveryEventArgs>? ResultDiscovered;
    event EventHandler<EngineCountersEventArgs>? CountersChanged;
    event EventHandler<EngineCompletedEventArgs>? Completed;
    Task StartAsync(ScanRequest request, CancellationToken cancellationToken);
    void Stop();
}
