using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace MinerSearch.Avalonia.Controls;

/// <summary>
/// Кольцевой индикатор прогресса (0–100) в стиле Aurora.
/// </summary>
public class RingControl : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<RingControl, double>(nameof(Value), 0);

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<RingControl, double>(nameof(StrokeThickness), 10);

    public static readonly StyledProperty<IBrush?> StrokeBrushProperty =
        AvaloniaProperty.Register<RingControl, IBrush?>(nameof(StrokeBrush));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<RingControl, IBrush?>(nameof(TrackBrush));

    static RingControl()
    {
        AffectsRender<RingControl>(ValueProperty, StrokeThicknessProperty, StrokeBrushProperty, TrackBrushProperty);
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public IBrush? StrokeBrush { get => GetValue(StrokeBrushProperty); set => SetValue(StrokeBrushProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    public override void Render(DrawingContext context)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0) return;
        double thickness = Math.Max(1, StrokeThickness);
        double radius = (size - thickness) / 2;
        if (radius <= 0) return;
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var track = TrackBrush ?? new SolidColorBrush(Color.Parse("#22FFFFFF"));
        var stroke = StrokeBrush ?? new SolidColorBrush(Color.Parse("#35E0C8"));

        var trackPen = new Pen(track, thickness, lineCap: PenLineCap.Round);
        context.DrawEllipse(null, trackPen, center, radius, radius);

        double value = Math.Clamp(Value, 0, 100);
        if (value <= 0.01) return;
        var strokePen = new Pen(stroke, thickness, lineCap: PenLineCap.Round);
        if (value >= 99.9)
        {
            context.DrawEllipse(null, strokePen, center, radius, radius);
            return;
        }
        double startAngle = -90.0;
        double sweep = value / 100.0 * 360.0;
        double endAngle = startAngle + sweep;
        Point ArcPoint(double angle)
        {
            double rad = angle * Math.PI / 180.0;
            return new Point(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));
        }
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(ArcPoint(startAngle), false);
            ctx.ArcTo(ArcPoint(endAngle), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise);
            ctx.EndFigure(false);
        }
        context.DrawGeometry(null, strokePen, geometry);
    }
}
