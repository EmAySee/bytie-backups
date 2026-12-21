using System.Windows;
using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;
using MediaSize = System.Windows.Size;

namespace PeytonVault.Controls;

/// <summary>
/// Precision octagonal/radial progress ring rendered around the Vault Core emblem.
/// </summary>
public sealed class VaultRingGauge : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(VaultRingGauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty =
        DependencyProperty.Register(nameof(TrackBrush), typeof(MediaBrush), typeof(VaultRingGauge),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IndicatorBrushProperty =
        DependencyProperty.Register(nameof(IndicatorBrush), typeof(MediaBrush), typeof(VaultRingGauge),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(VaultRingGauge),
            new FrameworkPropertyMetadata(5.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public MediaBrush? TrackBrush
    {
        get => (MediaBrush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public MediaBrush? IndicatorBrush
    {
        get => (MediaBrush?)GetValue(IndicatorBrushProperty);
        set => SetValue(IndicatorBrushProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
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

        var center = new MediaPoint(ActualWidth / 2.0, ActualHeight / 2.0);

        if (TrackBrush is not null)
        {
            var trackPen = new MediaPen(TrackBrush, thickness)
            {
                DashStyle = new DashStyle([2.5, 2.0], 0)
            };
            trackPen.Freeze();
            dc.DrawEllipse(null, trackPen, center, radius, radius);
        }

        var clamped = Math.Clamp(Value, 0.0, 100.0);
        if (clamped <= 0 || IndicatorBrush is null)
        {
            return;
        }

        var indicatorPen = new MediaPen(IndicatorBrush, thickness)
        {
            StartLineCap = PenLineCap.Flat,
            EndLineCap = PenLineCap.Flat
        };
        indicatorPen.Freeze();

        if (clamped >= 99.99)
        {
            dc.DrawEllipse(null, indicatorPen, center, radius, radius);
            return;
        }

        var angleDegrees = clamped / 100.0 * 360.0;
        var startRad = -Math.PI / 2.0;
        var endRad = startRad + (angleDegrees * Math.PI / 180.0);

        var startPt = new MediaPoint(
            center.X + radius * Math.Cos(startRad),
            center.Y + radius * Math.Sin(startRad));

        var endPt = new MediaPoint(
            center.X + radius * Math.Cos(endRad),
            center.Y + radius * Math.Sin(endRad));

        var arcGeom = new StreamGeometry();
        using (var ctx = arcGeom.Open())
        {
            ctx.BeginFigure(startPt, isFilled: false, isClosed: false);
            ctx.ArcTo(
                endPt,
                new MediaSize(radius, radius),
                rotationAngle: 0,
                isLargeArc: angleDegrees > 180.0,
                sweepDirection: SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: false);
        }

        arcGeom.Freeze();
        dc.DrawGeometry(null, indicatorPen, arcGeom);
    }
}
