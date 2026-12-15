using Avalonia.Media;
using MinerSearch.Avalonia.Models;
using MinerSearch.Avalonia.Services;

namespace MinerSearch.Avalonia.ViewModels;

public sealed class LogEntryVm
{
    public string Time { get; init; } = "";
    public string Text { get; init; } = "";
    public string Tone { get; init; } = "info";

    public IBrush Foreground => Tone switch
    {
        "danger" => new SolidColorBrush(Color.Parse("#FF7B7B")),
        "warn" => new SolidColorBrush(Color.Parse("#F2BD6B")),
        "ok" => new SolidColorBrush(Color.Parse("#6FDCAB")),
        _ => new SolidColorBrush(Color.Parse("#C9D2F0")),
    };
}

public sealed class StageOptionVm : ObservableObject
{
    private bool _isEnabled;
    private readonly Action _changed;

    public string Id { get; }
    public string Name { get; }
    public string Desc { get; }

    public StageOptionVm(string id, string name, string desc, bool enabled, Action changed)
    {
        Id = id; Name = name; Desc = desc; _isEnabled = enabled; _changed = changed;
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value)) _changed();
        }
    }
}

public sealed class StageVm : ObservableObject
{
    private EngineStageStatus _status;
    private double _progress;
    private string _note = "";
    private readonly string _id;

    public StageVm(string id, int index, string name, string desc, EngineStageStatus status)
    {
        _id = id; Index = index; Name = name; Desc = desc; _status = status; _note = desc;
    }

    public string Id => _id;
    public int Index { get; }
    public string Name { get; }
    public string Desc { get; }
    public string NumberText => (Index + 1).ToString("00");

    public EngineStageStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                RaiseAll(nameof(StatusText), nameof(StatusBrush), nameof(RingLabel), nameof(IsActive));
            }
        }
    }

    public double Progress
    {
        get => _progress;
        set
        {
            if (SetProperty(ref _progress, value)) RaiseAll(nameof(RingLabel));
        }
    }

    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value);
    }

    public bool IsActive => _status == EngineStageStatus.Active;

    public string StatusText => _status switch
    {
        EngineStageStatus.Done => "Готово",
        EngineStageStatus.Active => "Проверка",
        EngineStageStatus.Stopped => "Остановлен",
        EngineStageStatus.Skipped => "Отключён",
        _ => "Ожидает",
    };

    public string RingLabel => _status == EngineStageStatus.Done ? "✓" : Math.Round(_progress).ToString("0");

    public IBrush StatusBrush => Palette.StatusForeground(_status);
    public IBrush RingBrush => _status == EngineStageStatus.Done ? Palette.Ok : _status == EngineStageStatus.Active ? Palette.Accent : Palette.Muted;
    public IBrush TextBrush => _status == EngineStageStatus.Skipped ? Palette.Muted : Palette.Text;
    public IBrush NoteBrush => Palette.Muted;

    public void RefreshTheme() => RaiseAll(nameof(StatusBrush), nameof(RingBrush), nameof(TextBrush), nameof(NoteBrush));
}

public sealed class ResultVm : ObservableObject
{
    public ResultDef Def { get; }
    public string Id => Def.Id;
    public string Type => Def.Type;
    public string Severity => Def.Severity;
    public string Path => Def.Path;
    public string ClassName => Def.ClassName;
    public string Note => Def.Note;
    public string Sha => Def.Sha;
    public bool HasSha => !string.IsNullOrEmpty(Def.Sha);
    public string ShaShort => HasSha ? $"SHA-256: {Def.Sha[..Math.Min(24, Def.Sha.Length)]}…" : "";
    public bool IsUnknown => Def.Unknown;

    private string _action;
    private string _outcome;

    public ResultVm(ResultDef def, string action, string outcome)
    {
        Def = def; _action = action; _outcome = outcome;
    }

    public string Action
    {
        get => _action;
        set
        {
            if (SetProperty(ref _action, value))
                RaiseAll(nameof(ActionForeground), nameof(ActionBackground), nameof(ActionBorder), nameof(IsSkippedOutcome));
        }
    }

    public string Outcome
    {
        get => _outcome;
        set
        {
            if (SetProperty(ref _outcome, value))
                RaiseAll(nameof(ActionForeground), nameof(ActionBackground), nameof(ActionBorder), nameof(IsSkippedOutcome));
        }
    }

    public bool IsSkippedOutcome => _outcome == "skipped";
    public bool ShowRebootTag => Def.Reboot;

    public string RebootTagText { get; set; } = "Требует перезагрузки";
    public bool RebootTagDone { get; set; }
    public void SetRebootDone(bool done)
    {
        RebootTagDone = done;
        RebootTagText = done ? "Удалён при перезагрузке" : "Требует перезагрузки";
        RaiseAll(nameof(RebootTagText), nameof(RebootForeground), nameof(RebootBackground), nameof(RebootBorder));
    }

    public IBrush SeverityForeground => Palette.SeverityForeground(Severity);
    public IBrush SeverityBackground => Palette.SeverityBackground(Severity);
    public IBrush SeverityBorder => Palette.SeverityBorder(Severity);
    public IBrush RowAccent => Palette.SeverityForeground(Severity);
    public IBrush ActionForeground => _outcome == "skipped" ? Palette.Muted : _outcome == "suspicious" ? Palette.Warn : Palette.Ok;
    public IBrush ActionBackground => _outcome == "skipped"
        ? new SolidColorBrush(Color.Parse(Palette.IsDark ? "#14FFFFFF" : "#0D14172B"))
        : _outcome == "suspicious"
            ? new SolidColorBrush(Color.Parse(Palette.IsDark ? "#26FFC46B" : "#1AA35B00"))
            : new SolidColorBrush(Color.Parse(Palette.IsDark ? "#2645E6A8" : "#1A0E8A5F"));
    public IBrush ActionBorder => _outcome == "skipped" ? Palette.Muted : _outcome == "suspicious" ? Palette.Warn : Palette.Ok;
    public IBrush RebootForeground => RebootTagDone ? Palette.Ok : Palette.Danger;
    public IBrush RebootBackground => new SolidColorBrush(Color.Parse(
        RebootTagDone
            ? (Palette.IsDark ? "#2645E6A8" : "#1A0E8A5F")
            : (Palette.IsDark ? "#26FF6B81" : "#1AD92D4B")));
    public IBrush RebootBorder => new SolidColorBrush(Color.Parse(
        RebootTagDone
            ? (Palette.IsDark ? "#5945E6A8" : "#590E8A5F")
            : (Palette.IsDark ? "#59FF6B81" : "#59D92D4B")));

    public IBrush PathBrush => Palette.Text;
    public IBrush NoteBrush => Palette.Muted;
    public IBrush ShaBrush => Palette.Muted;
    public IBrush ClassBrush => Palette.Text;
    public IBrush TypeBrush => SeverityForeground;

    public void RefreshTheme()
    {
        RaiseAll(
            nameof(SeverityForeground), nameof(SeverityBackground), nameof(SeverityBorder), nameof(RowAccent),
            nameof(ActionForeground), nameof(ActionBackground), nameof(ActionBorder),
            nameof(RebootForeground), nameof(RebootBackground), nameof(RebootBorder),
            nameof(PathBrush), nameof(NoteBrush), nameof(ShaBrush), nameof(ClassBrush), nameof(TypeBrush));
    }
}

public sealed class ReviewItemVm : ObservableObject
{
    public const string Placeholder = "Выберите действие…";
    public static readonly string[] ActionLabels = new[] { Placeholder }.Concat(AppData.ReviewActions.Select(a => a.Label)).ToArray();

    private readonly Action _changed;
    private string _selectedActionLabel = Placeholder;

    public ResultDef Def { get; }
    public string Id => Def.Id;
    public string Path => Def.Path;
    public string ClassName => Def.ClassName;
    public string Reason => Def.Reason;
    public string ShaShort => $"SHA-256: {Def.Sha[..Math.Min(32, Def.Sha.Length)]}…";
    public string RecommendedLabel => AppData.ReviewActions.FirstOrDefault(a => a.Value == Def.Recommended)?.Label ?? "—";
    public string RecommendedValue => Def.Recommended;
    public IReadOnlyList<string> ActionOptions => ActionLabels;

    public ReviewItemVm(ResultDef def, Action changed)
    {
        Def = def; _changed = changed;
    }

    public string SelectedActionLabel
    {
        get => _selectedActionLabel;
        set
        {
            if (SetProperty(ref _selectedActionLabel, value))
            {
                RaiseAll(nameof(SelectedActionValue), nameof(MatchesRecommendation), nameof(IsChosen));
                _changed();
            }
        }
    }

    public string SelectedActionValue => AppData.ReviewActions.FirstOrDefault(a => a.Label == _selectedActionLabel)?.Value ?? "";
    public bool IsChosen => !string.IsNullOrEmpty(SelectedActionLabel) && SelectedActionLabel != Placeholder;
    public bool MatchesRecommendation => IsChosen && SelectedActionValue == Def.Recommended;

    public IBrush PathBrush => Palette.Text;
    public IBrush ReasonBrush => Palette.Text;
    public IBrush MutedBrush => Palette.Muted;
    public IBrush RecForeground => Palette.Accent;
    public IBrush RecBackground => new SolidColorBrush(Color.Parse(Palette.IsDark ? "#2035E0C8" : "#1A0D9488"));
    public IBrush RecBorder => new SolidColorBrush(Color.Parse(Palette.IsDark ? "#5935E0C8" : "#590D9488"));
    public IBrush CardBorder => Palette.Accent2;
    public IBrush MatchBrush => Palette.Ok;
    public IBrush SelectedBorder => IsChosen ? Palette.Accent : new SolidColorBrush(Color.Parse(Palette.IsDark ? "#3DFFFFFF" : "#331E2350"));

    public void RefreshTheme()
    {
        RaiseAll(nameof(PathBrush), nameof(ReasonBrush), nameof(MutedBrush), nameof(RecForeground), nameof(RecBackground),
            nameof(RecBorder), nameof(CardBorder), nameof(MatchBrush), nameof(SelectedBorder));
    }
}

public sealed class QuarantineItemVm : ObservableObject
{
    private bool _isSelected;

    public QuarantineDef Def { get; }
    public string Id => Def.Id;
    public string Kind => Def.Kind;
    public string Title => Def.Title;
    public string Path => Def.Path;
    public string Size => Def.Size;
    public string Date => Def.Date;
    public string Threat => Def.Threat;
    public RelayCommand RestoreCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public QuarantineItemVm(QuarantineDef def, Action<QuarantineItemVm> onRestore, Action<QuarantineItemVm> onDelete, Action onSelectionChanged)
    {
        Def = def;
        RestoreCommand = new RelayCommand(() => onRestore(this));
        DeleteCommand = new RelayCommand(() => onDelete(this));
        _onSelectionChanged = onSelectionChanged;
    }

    private readonly Action _onSelectionChanged;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value)) _onSelectionChanged();
        }
    }

    public IBrush KindForeground => Palette.KindForeground(Kind);
    public IBrush KindBorder => Palette.KindBorder(Kind);
    public IBrush TitleBrush => Palette.Text;
    public IBrush PathBrush => Palette.Muted;
    public IBrush TextBrush => Palette.Text;
    public IBrush MutedBrush => Palette.Muted;
    public IBrush LinkBrush => Palette.Accent;
    public IBrush DangerBrush => Palette.Danger;
    public IBrush RowBackground => IsSelected
        ? new SolidColorBrush(Color.Parse(Palette.IsDark ? "#1F35E0C8" : "#1A0D9488"))
        : Brushes.Transparent;

    public void RefreshSelection() => RaiseAll(nameof(RowBackground));

    public void RefreshTheme()
    {
        RaiseAll(nameof(KindForeground), nameof(KindBorder), nameof(TitleBrush), nameof(PathBrush), nameof(TextBrush),
            nameof(MutedBrush), nameof(LinkBrush), nameof(DangerBrush), nameof(RowBackground));
    }
}
