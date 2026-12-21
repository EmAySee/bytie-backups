using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PeytonVault.Core.Health;

namespace PeytonVault.Mac.Controls;

/// <summary>
/// Architectural bar + trend-line chart visualizing historical protected data volume changes.
/// </summary>
public sealed class DataTrendChart : Control
{
    public static readonly StyledProperty<IReadOnlyList<DataFootprintPoint>?> DataPointsProperty =
        AvaloniaProperty.Register<DataTrendChart, IReadOnlyList<DataFootprintPoint>?>(nameof(DataPoints));

    public static readonly StyledProperty<IBrush?> PrimaryBrushProperty =
        AvaloniaProperty.Register<DataTrendChart, IBrush?>(nameof(PrimaryBrush));

    public static readonly StyledProperty<IBrush?> SecondaryBrushProperty =
        AvaloniaProperty.Register<DataTrendChart, IBrush?>(nameof(SecondaryBrush));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<DataTrendChart, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> MutedTextBrushProperty =
        AvaloniaProperty.Register<DataTrendChart, IBrush?>(nameof(MutedTextBrush));

    static DataTrendChart()
    {
        AffectsRender<DataTrendChart>(
            DataPointsProperty,
            PrimaryBrushProperty,
            SecondaryBrushProperty,
            TrackBrushProperty,
            MutedTextBrushProperty);
    }

    public IReadOnlyList<DataFootprintPoint>? DataPoints
    {
        get => GetValue(DataPointsProperty);
        set => SetValue(DataPointsProperty, value);
    }

    public IBrush? PrimaryBrush
    {
        get => GetValue(PrimaryBrushProperty);
        set => SetValue(PrimaryBrushProperty, value);
    }

    public IBrush? SecondaryBrush
    {
        get => GetValue(SecondaryBrushProperty);
        set => SetValue(SecondaryBrushProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public IBrush? MutedTextBrush
    {
        get => GetValue(MutedTextBrushProperty);
        set => SetValue(MutedTextBrushProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 40 || h <= 24)
        {
            return;
        }

        var points = DataPoints;
        var muted = MutedTextBrush ?? Brushes.Gray;
        var primary = PrimaryBrush ?? Brushes.MediumSpringGreen;
        var secondary = SecondaryBrush ?? Brushes.DeepSkyBlue;
        var track = TrackBrush ?? Brushes.DimGray;

        if (points is null || points.Count == 0)
        {
            var emptyText = new FormattedText(
                "Run backups to chart your protected data footprint over time",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default),
                11.5,
                muted);
            context.DrawText(emptyText, new Point(0, (h - emptyText.Height) / 2.0));
            return;
        }

        var maxBytes = Math.Max(1L, points.Max(p => p.TotalProtectedBytes));
        var plotTop = 6.0;
        var plotBottom = h - 6.0;
        var plotHeight = Math.Max(10.0, plotBottom - plotTop);

        var count = points.Count;
        var slotWidth = w / Math.Max(count, 1);
        var barWidth = Math.Clamp(slotWidth * 0.55, 6.0, 26.0);

        context.DrawLine(new Pen(track, 1.0), new Point(0, plotBottom), new Point(w, plotBottom));

        var linePoints = new List<Point>(count);

        for (var i = 0; i < count; i++)
        {
            var pt = points[i];
            var ratio = (double)pt.TotalProtectedBytes / maxBytes;
            var barHeight = Math.Max(4.0, ratio * plotHeight);
            var centerX = (i + 0.5) * slotWidth;
            var barX = centerX - (barWidth / 2.0);
            var barY = plotBottom - barHeight;

            var barBrush = pt.ProtectedBytesDelta >= 0 ? primary : secondary;
            context.FillRectangle(barBrush, new Rect(barX, barY, barWidth, barHeight));
            linePoints.Add(new Point(centerX, barY));
        }

        if (linePoints.Count > 1)
        {
            var linePen = new Pen(secondary, 1.6);
            for (var i = 1; i < linePoints.Count; i++)
            {
                context.DrawLine(linePen, linePoints[i - 1], linePoints[i]);
            }
        }

        foreach (var node in linePoints)
        {
            var rad = 45.0 * Math.PI / 180.0;
            var m = Matrix.CreateTranslation(-node.X, -node.Y)
                * Matrix.CreateRotation(rad)
                * Matrix.CreateTranslation(node.X, node.Y);
            using (context.PushTransform(m))
            {
                context.FillRectangle(secondary, new Rect(node.X - 2.5, node.Y - 2.5, 5, 5));
            }
        }
    }
}
