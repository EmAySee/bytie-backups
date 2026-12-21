using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PeytonVault.Core.Health;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaFontFamily = System.Windows.Media.FontFamily;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;

namespace PeytonVault.Controls;

/// <summary>
/// Architectural bar + trend-line chart visualizing historical protected data volume changes.
/// </summary>
public sealed class DataTrendChart : FrameworkElement
{
    public static readonly DependencyProperty DataPointsProperty =
        DependencyProperty.Register(nameof(DataPoints), typeof(IReadOnlyList<DataFootprintPoint>), typeof(DataTrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PrimaryBrushProperty =
        DependencyProperty.Register(nameof(PrimaryBrush), typeof(MediaBrush), typeof(DataTrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SecondaryBrushProperty =
        DependencyProperty.Register(nameof(SecondaryBrush), typeof(MediaBrush), typeof(DataTrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty =
        DependencyProperty.Register(nameof(TrackBrush), typeof(MediaBrush), typeof(DataTrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MutedTextBrushProperty =
        DependencyProperty.Register(nameof(MutedTextBrush), typeof(MediaBrush), typeof(DataTrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<DataFootprintPoint>? DataPoints
    {
        get => (IReadOnlyList<DataFootprintPoint>?)GetValue(DataPointsProperty);
        set => SetValue(DataPointsProperty, value);
    }

    public MediaBrush? PrimaryBrush
    {
        get => (MediaBrush?)GetValue(PrimaryBrushProperty);
        set => SetValue(PrimaryBrushProperty, value);
    }

    public MediaBrush? SecondaryBrush
    {
        get => (MediaBrush?)GetValue(SecondaryBrushProperty);
        set => SetValue(SecondaryBrushProperty, value);
    }

    public MediaBrush? TrackBrush
    {
        get => (MediaBrush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public MediaBrush? MutedTextBrush
    {
        get => (MediaBrush?)GetValue(MutedTextBrushProperty);
        set => SetValue(MutedTextBrushProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 40 || h <= 24)
        {
            return;
        }

        var points = DataPoints;
        var muted = MutedTextBrush ?? MediaBrushes.Gray;
        var primary = PrimaryBrush ?? MediaBrushes.MediumSpringGreen;
        var secondary = SecondaryBrush ?? MediaBrushes.DeepSkyBlue;
        var track = TrackBrush ?? MediaBrushes.DimGray;

        if (points is null || points.Count == 0)
        {
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var emptyText = new FormattedText(
                "Run backups to chart your protected data footprint over time",
                CultureInfo.CurrentCulture,
                System.Windows.FlowDirection.LeftToRight,
                new Typeface(new MediaFontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                11.5,
                muted,
                dpi);
            dc.DrawText(emptyText, new MediaPoint(0, (h - emptyText.Height) / 2.0));
            return;
        }

        var maxBytes = Math.Max(1L, points.Max(p => p.TotalProtectedBytes));
        var plotTop = 6.0;
        var plotBottom = h - 6.0;
        var plotHeight = Math.Max(10.0, plotBottom - plotTop);

        var count = points.Count;
        var slotWidth = w / Math.Max(count, 1);
        var barWidth = Math.Clamp(slotWidth * 0.55, 6.0, 26.0);

        var trackPen = new MediaPen(track, 1.0);
        trackPen.Freeze();
        dc.DrawLine(trackPen, new MediaPoint(0, plotBottom), new MediaPoint(w, plotBottom));

        var linePoints = new List<MediaPoint>(count);

        for (var i = 0; i < count; i++)
        {
            var pt = points[i];
            var ratio = (double)pt.TotalProtectedBytes / maxBytes;
            var barHeight = Math.Max(4.0, ratio * plotHeight);
            var centerX = (i + 0.5) * slotWidth;
            var barX = centerX - (barWidth / 2.0);
            var barY = plotBottom - barHeight;

            var barBrush = pt.ProtectedBytesDelta >= 0 ? primary : secondary;
            dc.DrawRectangle(barBrush, null, new Rect(barX, barY, barWidth, barHeight));
            linePoints.Add(new MediaPoint(centerX, barY));
        }

        if (linePoints.Count > 1)
        {
            var linePen = new MediaPen(secondary, 1.6);
            linePen.Freeze();

            for (var i = 1; i < linePoints.Count; i++)
            {
                dc.DrawLine(linePen, linePoints[i - 1], linePoints[i]);
            }
        }

        foreach (var node in linePoints)
        {
            dc.PushTransform(new RotateTransform(45, node.X, node.Y));
            dc.DrawRectangle(secondary, null, new Rect(node.X - 2.5, node.Y - 2.5, 5, 5));
            dc.Pop();
        }
    }
}
