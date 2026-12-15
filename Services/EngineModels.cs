namespace MinerSearch.Avalonia.Services;

/// <summary>Итоговый объект проверки, не зависящий от конкретного движка.</summary>
public sealed class EngineResult
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public string Severity { get; set; } = "unknown";
    public string Stage { get; set; } = "";
    public string Path { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string Action { get; set; } = "";
    public string Outcome { get; set; } = "unknown";
    public string Note { get; set; } = "";
    public string Sha { get; set; } = "";
    public bool Reboot { get; set; }
    public bool Unknown { get; set; }
    public string Recommended { get; set; } = "";
    public string Reason { get; set; } = "";
}

/// <summary>Неизвестный объект, по которому требуется решение пользователя.</summary>
public sealed class EngineReviewItem
{
    public string Id { get; set; } = "";
    public string Path { get; set; } = "";
    public string ClassName { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Sha { get; set; } = "";
    public string Recommended { get; set; } = "";
}

public sealed class EngineReviewEventArgs : EventArgs
{
    public IReadOnlyList<EngineReviewItem> Items { get; init; } = Array.Empty<EngineReviewItem>();
}

/// <summary>Элемент карантина из реального хранилища QuarantineManager.</summary>
public sealed class EngineQuarantineItem
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "Файл";
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Size { get; set; } = "";
    public string Date { get; set; } = "";
    public string Threat { get; set; } = "";
}
