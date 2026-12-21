using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaFontFamily = System.Windows.Media.FontFamily;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;

namespace PeytonVault.Controls;

/// <summary>
/// Classic Pip-Boy centerpiece: glowing phosphor-outline Vault Pup surrounded by 6 subsystem condition bars.
/// </summary>
public sealed class PipPupHudControl : FrameworkElement
{
    public static readonly DependencyProperty PrimaryBrushProperty =
        DependencyProperty.Register(nameof(PrimaryBrush), typeof(MediaBrush), typeof(PipPupHudControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SecondaryBrushProperty =
        DependencyProperty.Register(nameof(SecondaryBrush), typeof(MediaBrush), typeof(PipPupHudControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SurfaceBrushProperty =
        DependencyProperty.Register(nameof(SurfaceBrush), typeof(MediaBrush), typeof(PipPupHudControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MutedBrushProperty =
        DependencyProperty.Register(nameof(MutedBrush), typeof(MediaBrush), typeof(PipPupHudControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsSourceOkProperty =
        DependencyProperty.Register(nameof(IsSourceOk), typeof(bool), typeof(PipPupHudControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsDestinationOkProperty =
        DependencyProperty.Register(nameof(IsDestinationOk), typeof(bool), typeof(PipPupHudControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SubtitleTextProperty =
        DependencyProperty.Register(nameof(SubtitleText), typeof(string), typeof(PipPupHudControl),
            new FrameworkPropertyMetadata("Bytey • Vault Pup", FrameworkPropertyMetadataOptions.AffectsRender));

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

    public MediaBrush? SurfaceBrush
    {
        get => (MediaBrush?)GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    public MediaBrush? MutedBrush
    {
        get => (MediaBrush?)GetValue(MutedBrushProperty);
        set => SetValue(MutedBrushProperty, value);
    }

    public bool IsSourceOk
    {
        get => (bool)GetValue(IsSourceOkProperty);
        set => SetValue(IsSourceOkProperty, value);
    }

    public bool IsDestinationOk
    {
        get => (bool)GetValue(IsDestinationOkProperty);
        set => SetValue(IsDestinationOkProperty, value);
    }

    public string SubtitleText
    {
        get => (string)GetValue(SubtitleTextProperty);
        set => SetValue(SubtitleTextProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 160 || h < 120)
        {
            return;
        }

        var primary = PrimaryBrush ?? MediaBrushes.LimeGreen;
        var secondary = SecondaryBrush ?? MediaBrushes.DeepSkyBlue;
        var surface = SurfaceBrush ?? MediaBrushes.Black;
        var muted = MutedBrush ?? MediaBrushes.DarkSlateGray;

        var outlinePen = new MediaPen(primary, 2.2)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        outlinePen.Freeze();

        var cx = w / 2.0;
        var cy = (h - 24.0) / 2.0 + 4.0;

        // 1. Six Pip-Boy Condition Bars surrounding the Vault Pup (like Vault Boy's limb bars)
        DrawConditionBar(dc, cx - 18, cy - 52, 36, 5, primary, "HASH", true);
        DrawConditionBar(dc, cx - 94, cy - 26, 40, 5, IsSourceOk ? primary : muted, "SRC", IsSourceOk);
        DrawConditionBar(dc, cx + 54, cy - 26, 40, 5, IsDestinationOk ? primary : muted, "DST", IsDestinationOk);
        DrawConditionBar(dc, cx - 18, cy + 4, 36, 5, primary, "VAULT", true);
        DrawConditionBar(dc, cx - 94, cy + 28, 40, 5, primary, "STREAK", true);
        DrawConditionBar(dc, cx + 54, cy + 28, 40, 5, secondary, "ARCH", true);

        // 2. Glowing Phosphor-Outline Standing Vault Pup (Dogmeat style!)
        // Tail
        dc.DrawLine(outlinePen, new MediaPoint(cx - 18, cy + 22), new MediaPoint(cx - 32, cy + 10));

        // Body torso & legs
        var bodyGeom = new StreamGeometry();
        using (var ctx = bodyGeom.Open())
        {
            ctx.BeginFigure(new MediaPoint(cx - 14, cy + 6), true, true);
            ctx.LineTo(new MediaPoint(cx + 14, cy + 6), true, false);
            ctx.LineTo(new MediaPoint(cx + 18, cy + 36), true, false);
            ctx.LineTo(new MediaPoint(cx + 9, cy + 36), true, false);
            ctx.LineTo(new MediaPoint(cx + 6, cy + 22), true, false);
            ctx.LineTo(new MediaPoint(cx - 6, cy + 22), true, false);
            ctx.LineTo(new MediaPoint(cx - 9, cy + 36), true, false);
            ctx.LineTo(new MediaPoint(cx - 18, cy + 36), true, false);
        }
        bodyGeom.Freeze();
        dc.DrawGeometry(surface, outlinePen, bodyGeom);

        // Front paws raised cheerfully (Vault Boy pose!)
        dc.DrawLine(outlinePen, new MediaPoint(cx - 15, cy + 12), new MediaPoint(cx - 30, cy + 4));
        dc.DrawLine(outlinePen, new MediaPoint(cx + 15, cy + 12), new MediaPoint(cx + 30, cy + 4));

        // Floppy ears
        var earL = new StreamGeometry();
        using (var ctx = earL.Open())
        {
            ctx.BeginFigure(new MediaPoint(cx - 14, cy - 26), true, true);
            ctx.LineTo(new MediaPoint(cx - 26, cy - 16), true, false);
            ctx.LineTo(new MediaPoint(cx - 24, cy - 2), true, false);
            ctx.LineTo(new MediaPoint(cx - 14, cy - 8), true, false);
        }
        earL.Freeze();

        var earR = new StreamGeometry();
        using (var ctx = earR.Open())
        {
            ctx.BeginFigure(new MediaPoint(cx + 14, cy - 26), true, true);
            ctx.LineTo(new MediaPoint(cx + 26, cy - 16), true, false);
            ctx.LineTo(new MediaPoint(cx + 24, cy - 2), true, false);
            ctx.LineTo(new MediaPoint(cx + 14, cy - 8), true, false);
        }
        earR.Freeze();

        dc.DrawGeometry(surface, outlinePen, earL);
        dc.DrawGeometry(surface, outlinePen, earR);

        // Pup head
        dc.DrawEllipse(surface, outlinePen, new MediaPoint(cx, cy - 18), 18, 16);

        // Eyes & nose & smile in phosphor
        dc.DrawEllipse(primary, null, new MediaPoint(cx - 6, cy - 21), 2.3, 2.5);
        dc.DrawEllipse(primary, null, new MediaPoint(cx + 6, cy - 21), 2.3, 2.5);

        var nose = new StreamGeometry();
        using (var ctx = nose.Open())
        {
            ctx.BeginFigure(new MediaPoint(cx - 3.5, cy - 15), true, true);
            ctx.LineTo(new MediaPoint(cx + 3.5, cy - 15), true, false);
            ctx.LineTo(new MediaPoint(cx, cy - 11.5), true, false);
        }
        nose.Freeze();
        dc.DrawGeometry(primary, null, nose);

        dc.DrawLine(outlinePen, new MediaPoint(cx - 4, cy - 9.5), new MediaPoint(cx, cy - 8));
        dc.DrawLine(outlinePen, new MediaPoint(cx, cy - 8), new MediaPoint(cx + 4, cy - 9.5));

        // 3. Caption underneath ("Bytey • Vault Keeper")
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var label = new FormattedText(
            SubtitleText ?? "Bytey",
            CultureInfo.CurrentCulture,
            System.Windows.FlowDirection.LeftToRight,
            new Typeface(new MediaFontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
            12.5,
            primary,
            dpi);

        dc.DrawText(label, new MediaPoint(cx - label.Width / 2.0, h - label.Height - 2));
    }

    private void DrawConditionBar(DrawingContext dc, double x, double y, double w, double h, MediaBrush fill, string tag, bool active)
    {
        var pen = new MediaPen(fill, 1.0);
        pen.Freeze();
        if (active)
        {
            dc.DrawRectangle(fill, null, new Rect(x, y, w, h));
        }
        else
        {
            dc.DrawRectangle(null, pen, new Rect(x, y, w, h));
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var label = new FormattedText(
            tag,
            CultureInfo.CurrentCulture,
            System.Windows.FlowDirection.LeftToRight,
            new Typeface(new MediaFontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
            9.0,
            fill,
            dpi);
        dc.DrawText(label, new MediaPoint(x + (w - label.Width) / 2.0, y - 12));
    }
}
