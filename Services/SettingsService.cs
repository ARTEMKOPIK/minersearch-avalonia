using System.Text;
using System.Text.Json;
using MinerSearch.Avalonia.Models;

namespace MinerSearch.Avalonia.Services;

/// <summary>
/// Сохранение настроек в %AppData%\MinerSearch\settings.json (на Linux — в конфиг-каталог пользователя).
/// Файл создаётся атомарно, ошибки записи не роняют приложение.
/// </summary>
public static class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string SettingsDirectory
    {
        get
        {
            string? overrideDir = Environment.GetEnvironmentVariable("MINERSEARCH_SETTINGS_DIR");
            if (!string.IsNullOrWhiteSpace(overrideDir)) return overrideDir;
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(appData))
            {
                string? envAppData = Environment.GetEnvironmentVariable("APPDATA");
                if (!string.IsNullOrWhiteSpace(envAppData)) appData = envAppData;
                else appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            }
            return Path.Combine(appData, "MinerSearch");
        }
    }

    public static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            string path = SettingsFilePath;
            if (!File.Exists(path)) return new AppSettings();
            string json = File.ReadAllText(path, Encoding.UTF8);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            if (string.IsNullOrWhiteSpace(settings.UpdateChannel)) settings.UpdateChannel = "stable";
            settings.GitHubToken ??= "";
            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static bool Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            string path = SettingsFilePath;
            string temp = path + ".tmp";
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            File.Move(temp, path, true);
            if (!OperatingSystem.IsWindows())
            {
                try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}
