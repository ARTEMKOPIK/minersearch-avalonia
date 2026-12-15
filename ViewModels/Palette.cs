using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using MinerSearch.Avalonia.Services;

namespace MinerSearch.Avalonia.ViewModels;

/// <summary>
/// Палитра Aurora с учётом текущей темы (тёмная по умолчанию).
/// </summary>
public static class Palette
{
    public static bool IsDark { get; set; } = true;

    public static IBrush Brush(string dark, string light) => new SolidColorBrush(Color.Parse(IsDark ? dark : light));

    public static IBrush Accent => Brush("#35E0C8", "#0D9488");
    public static IBrush Accent2 => Brush("#A78BFA", "#7C3AED");
    public static IBrush Text => Brush("#EEF0FF", "#14172B");
    public static IBrush Muted => Brush("#A3ABCF", "#545B7E");
    public static IBrush Ok => Brush("#45E6A8", "#0E8A5F");
    public static IBrush Warn => Brush("#FFC46B", "#A35B00");
    public static IBrush Danger => Brush("#FF6B81", "#D92D4B");
    public static IBrush SevHigh => Brush("#FF9D6B", "#C2541B");
    public static IBrush AccentInk => Brush("#04131A", "#FFFFFF");

    public static IBrush SeverityForeground(string severity) => severity switch
    {
        "critical" => Danger,
        "high" => SevHigh,
        "medium" => Warn,
        _ => Accent2,
    };

    public static IBrush SeverityBackground(string severity)
    {
        bool d = IsDark;
        return severity switch
        {
            "critical" => new SolidColorBrush(Color.Parse(d ? "#26FF6B81" : "#1AD92D4B")),
            "high" => new SolidColorBrush(Color.Parse(d ? "#26FF9D6B" : "#1AC2541B")),
            "medium" => new SolidColorBrush(Color.Parse(d ? "#26FFC46B" : "#1AA35B00")),
            _ => new SolidColorBrush(Color.Parse(d ? "#26A78BFA" : "#1A7C3AED")),
        };
    }

    public static IBrush SeverityBorder(string severity)
    {
        bool d = IsDark;
        return severity switch
        {
            "critical" => new SolidColorBrush(Color.Parse(d ? "#66FF6B81" : "#66D92D4B")),
            "high" => new SolidColorBrush(Color.Parse(d ? "#66FF9D6B" : "#66C2541B")),
            "medium" => new SolidColorBrush(Color.Parse(d ? "#66FFC46B" : "#66A35B00")),
            _ => new SolidColorBrush(Color.Parse(d ? "#66A78BFA" : "#667C3AED")),
        };
    }

    public static IBrush KindForeground(string kind) => kind switch
    {
        "Файл" => Accent,
        "Задача" => Warn,
        "Служба" => Accent2,
        _ => Ok,
    };

    public static IBrush KindBorder(string kind) => kind switch
    {
        "Файл" => new SolidColorBrush(Color.Parse(IsDark ? "#5935E0C8" : "#590D9488")),
        "Задача" => new SolidColorBrush(Color.Parse(IsDark ? "#59FFC46B" : "#59A35B00")),
        "Служба" => new SolidColorBrush(Color.Parse(IsDark ? "#59A78BFA" : "#597C3AED")),
        _ => new SolidColorBrush(Color.Parse(IsDark ? "#5945E6A8" : "#590E8A5F")),
    };

    public static IBrush StatusForeground(EngineStageStatus status) => status switch
    {
        EngineStageStatus.Done => Ok,
        EngineStageStatus.Active => Accent,
        EngineStageStatus.Stopped => Warn,
        EngineStageStatus.Skipped => Muted,
        _ => Muted,
    };
}
