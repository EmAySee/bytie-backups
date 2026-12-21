using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PeytonVault.Mac.Controls;

/// <summary>
/// Precision radial progress ring rendered around the Vault Core plate.
/// </summary>
public sealed class VaultRingGauge : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<VaultRingGauge, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<VaultRingGauge, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> IndicatorBrushProperty =
        AvaloniaProperty.Register<VaultRingGauge, IBrush?>(nameof(IndicatorBrush));

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<VaultRingGauge, double>(nameof(StrokeThickness), 5.0);

    static VaultRingGauge()
    {
        AffectsRender<VaultRingGauge>(ValueProperty, TrackBrushProperty, IndicatorBrushProperty, StrokeThicknessProperty);
    }

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public IBrush? IndicatorBrush
    {
        get => GetValue(IndicatorBrushProperty);
        set => SetValue(IndicatorBrushProperty, value);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0)
        {
            return;
        }

        var thickness = Math.Max(1.0, StrokeThickness);
        var radius = (size - thickness) / 2.0;
        if (radius <= 0)
        {
            return;
        }

        var center = new Point(Bounds.Width / 2.0, Bounds.Height / 2.0);

        if (TrackBrush is not null)
        {
            var trackPen = new Pen(TrackBrush, thickness, new DashStyle([2.5, 2.0], 0));
            context.DrawEllipse(null, trackPen, center, radius, radius);
        }

        var clamped = Math.Clamp(Value, 0.0, 100.0);
        if (clamped <= 0 || IndicatorBrush is null)
        {
            return;
        }

        var indicatorPen = new Pen(IndicatorBrush, thickness, lineCap: PenLineCap.Flat);

        if (clamped >= 99.99)
        {
            context.DrawEllipse(null, indicatorPen, center, radius, radius);
            return;
        }

        var angleDegrees = clamped / 100.0 * 360.0;
        var startRad = -Math.PI / 2.0;
        var endRad = startRad + (angleDegrees * Math.PI / 180.0);

        var startPt = new Point(
            center.X + radius * Math.Cos(startRad),
            center.Y + radius * Math.Sin(startRad));

        var endPt = new Point(
            center.X + radius * Math.Cos(endRad),
            center.Y + radius * Math.Sin(endRad));

        var arcGeom = new StreamGeometry();
        using (var ctx = arcGeom.Open())
        {
            ctx.BeginFigure(startPt, isFilled: false);
            ctx.ArcTo(
                endPt,
                new Size(radius, radius),
                rotationAngle: 0,
                isLargeArc: angleDegrees > 180.0,
                sweepDirection: SweepDirection.Clockwise);
            ctx.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, indicatorPen, arcGeom);
    }
}
