using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace MinerSearch.Avalonia.Controls;

/// <summary>
/// Горизонтальная шкала прогресса со скруглёнными концами и градиентной заливкой.
/// </summary>
public class GradientProgress : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<GradientProgress, double>(nameof(Value), 0);

    public static readonly StyledProperty<IBrush?> FillBrushProperty =
        AvaloniaProperty.Register<GradientProgress, IBrush?>(nameof(FillBrush));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<GradientProgress, IBrush?>(nameof(TrackBrush));

    static GradientProgress()
    {
        AffectsRender<GradientProgress>(ValueProperty, FillBrushProperty, TrackBrushProperty);
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? FillBrush { get => GetValue(FillBrushProperty); set => SetValue(FillBrushProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        double r = h / 2;
        var track = TrackBrush ?? new SolidColorBrush(Color.Parse("#22FFFFFF"));
        var fill = FillBrush ?? new SolidColorBrush(Color.Parse("#35E0C8"));
        context.DrawRectangle(track, null, new Rect(0, 0, w, h), r, r);
        double value = Math.Clamp(Value, 0, 100);
        if (value <= 0) return;
        double fw = Math.Max(h, w * value / 100.0);
        using (context.PushClip(new RoundedRect(new Rect(0, 0, w, h), r)))
        {
            context.DrawRectangle(fill, null, new Rect(0, 0, Math.Min(w, fw), h), r, r);
        }
    }
}
