using MinerSearch.Avalonia.Models;

namespace MinerSearch.Avalonia.Services;

/// <summary>
/// Симулятор проверки: воспроизводит этапы и находки Aurora-прототипа с теми же
/// таймингами, что и веб-макет. Не обращается к диску, реестру и сети.
/// </summary>
public sealed class SimulationEngine : IEngine
{
    private CancellationTokenSource? _cts;
    private volatile bool _stopRequested;

    public bool IsRunning { get; private set; }

    public event EventHandler<EngineProgressEventArgs>? ProgressChanged;
    public event EventHandler<EngineLogEventArgs>? LogReceived;
    public event EventHandler<EngineDiscoveryEventArgs>? ResultDiscovered;
    public event EventHandler<EngineCountersEventArgs>? CountersChanged;
    public event EventHandler<EngineCompletedEventArgs>? Completed;

    private sealed record Step(int StageIdx, string StageId, int ItemIdx, string Item, bool IsStageStart, bool IsStageEnd);

    public async Task StartAsync(ScanRequest request, CancellationToken cancellationToken)
    {
        _stopRequested = false;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _cts.Token;
        IsRunning = true;

        try
        {
            var enabled = request.EnabledStages.ToHashSet();
            var orderedStages = AppData.Stages.Where(s => enabled.Contains(s.Id)).ToList();
            var steps = new List<Step>();
            foreach (var stage in orderedStages)
            {
                int stageIdx = Array.FindIndex(AppData.Stages, s => s.Id == stage.Id);
                for (int i = 0; i < stage.Items.Length; i++)
                {
                    steps.Add(new Step(
                        stageIdx,
                        stage.Id,
                        i,
                        stage.Items[i],
                        i == 0,
                        i == stage.Items.Length - 1));
                }
            }

            var tickMs = request.Mode == ScanMode.Quick ? 95 : request.Mode == ScanMode.Selective ? 120 : 150;
            var perStage = steps.GroupBy(s => s.StageId).ToDictionary(g => g.Key, g => g.ToList());
            var discovered = new List<string>();
            int cntNeutralized = 0, cntSuspicious = 0, cntSkipped = 0;
            int processed = 0;

            foreach (var stage in orderedStages)
            {
                var stageSteps = perStage[stage.Id];
                int stageNumber = orderedStages.IndexOf(stage) + 1;
                for (int i = 0; i < stageSteps.Count; i++)
                {
                    if (_stopRequested) break;
                    await Task.Delay(tickMs, token).ConfigureAwait(true);
                    if (_stopRequested) break;

                    var step = stageSteps[i];
                    processed++;
                    if (step.IsStageStart)
                    {
                        EmitLog($"[i] Этап {stageNumber}/{orderedStages.Count}: {stage.Name}");
                    }
                    EmitLog($"[.] {step.Item}");

                    double overall = (processed - 1) / (double)steps.Count * 100.0;
                    ProgressChanged?.Invoke(this, new EngineProgressEventArgs
                    {
                        StageId = stage.Id,
                        Status = EngineStageStatus.Active,
                        StagePercent = i / (double)stageSteps.Count * 100.0,
                        OverallPercent = overall,
                        CurrentItem = step.Item,
                        StageNumber = stageNumber,
                        StageCount = orderedStages.Count,
                        IsStageStart = step.IsStageStart,
                        IsStageEnd = step.IsStageEnd,
                    });

                    var hits = AppData.Results.Where(r => r.Stage == stage.Id && r.At == step.ItemIdx).ToList();
                    foreach (var hit in hits)
                    {
                        if (discovered.Contains(hit.Id)) continue;
                        discovered.Add(hit.Id);
                        ResultDiscovered?.Invoke(this, new EngineDiscoveryEventArgs { Result = hit });
                        foreach (var line in hit.Log) EmitLog(line);
                        if (!hit.Unknown)
                        {
                            if (hit.Outcome == "suspicious") cntSuspicious++;
                            else if (hit.Outcome == "neutralized") cntNeutralized++;
                            else if (hit.Outcome == "skipped") cntSkipped++;
                        }
                        CountersChanged?.Invoke(this, new EngineCountersEventArgs
                        {
                            Found = discovered.Count,
                            Neutralized = cntNeutralized,
                            Suspicious = cntSuspicious,
                            Skipped = cntSkipped,
                        });
                    }

                    if (step.IsStageEnd)
                    {
                        EmitLog($"[+] Этап завершён: {stage.Name}");
                        ProgressChanged?.Invoke(this, new EngineProgressEventArgs
                        {
                            StageId = stage.Id,
                            Status = EngineStageStatus.Done,
                            StagePercent = 100,
                            OverallPercent = processed / (double)steps.Count * 100.0,
                            CurrentItem = step.Item,
                            StageNumber = stageNumber,
                            StageCount = orderedStages.Count,
                            IsStageEnd = true,
                        });
                    }
                }
                if (_stopRequested) break;
            }

            bool stopped = _stopRequested;
            if (!stopped)
            {
                ProgressChanged?.Invoke(this, new EngineProgressEventArgs
                {
                    StageId = orderedStages.LastOrDefault()?.Id ?? "",
                    Status = EngineStageStatus.Done,
                    StagePercent = 100,
                    OverallPercent = 100,
                    CurrentItem = "",
                    StageNumber = orderedStages.Count,
                    StageCount = orderedStages.Count,
                    IsStageEnd = true,
                });
            }

            Completed?.Invoke(this, new EngineCompletedEventArgs { Stopped = stopped, DiscoveredIds = discovered });
        }
        catch (OperationCanceledException)
        {
            Completed?.Invoke(this, new EngineCompletedEventArgs { Stopped = true, DiscoveredIds = Array.Empty<string>() });
        }
        finally
        {
            IsRunning = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    public void Stop()
    {
        _stopRequested = true;
        try { _cts?.Cancel(); } catch { }
    }

    private void EmitLog(string text)
    {
        string tone = text.StartsWith("[!!!]") ? "danger"
            : text.StartsWith("[!!]") ? "warn"
            : text.StartsWith("[+]") ? "ok"
            : text.StartsWith("[!") ? "warn"
            : "info";
        LogReceived?.Invoke(this, new EngineLogEventArgs { Text = text, Tone = tone });
    }
}
