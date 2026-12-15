namespace MinerSearch.Avalonia.Models;

/// <summary>Настройки приложения, сохраняемые в %AppData%\MinerSearch\settings.json.</summary>
public sealed class AppSettings
{
    public bool IsDarkTheme { get; set; } = true;
    public bool IsEnglish { get; set; }
    public bool StatisticsEnabled { get; set; } = true;
    public bool AutoAccept { get; set; }

    // Автообновление
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoInstallUpdates { get; set; }
    public string GitHubToken { get; set; } = "";
    public string UpdateChannel { get; set; } = "stable";
    public string? LastUpdateCheckUtc { get; set; }
}
