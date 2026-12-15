using System.Reflection;

namespace MinerSearch.Avalonia.Services;

/// <summary>
/// Единый источник версии приложения (из атрибута сборки, без хардкода в UI).
/// </summary>
public static class AppInfo
{
    public static string Version { get; } = ResolveVersion();
    public static string VersionText => "v" + Version;

    private static string ResolveVersion()
    {
        try
        {
            var assembly = typeof(AppInfo).Assembly;
            string? raw = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(raw))
            {
                int plus = raw.IndexOf('+');
                if (plus >= 0) raw = raw[..plus];
                raw = raw.Trim();
                if (raw.StartsWith("v", StringComparison.OrdinalIgnoreCase)) raw = raw[1..];
                if (!string.IsNullOrWhiteSpace(raw)) return raw;
            }
            var v = assembly.GetName().Version;
            if (v != null)
                return v.Revision > 0 ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
        catch { }
        return "0.0.0";
    }
}
