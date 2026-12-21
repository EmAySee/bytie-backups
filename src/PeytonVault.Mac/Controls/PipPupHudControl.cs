using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PeytonVault.Mac.Controls;

/// <summary>
/// Classic Pip-Boy centerpiece: glowing phosphor-outline Vault Pup surrounded by 6 subsystem condition bars.
/// </summary>
public sealed class PipPupHudControl : Control
{
    private static readonly FontFamily MonoFont = new("Menlo, Monaco, Consolas, monospace");

    public static readonly StyledProperty<IBrush?> PrimaryBrushProperty =
        AvaloniaProperty.Register<PipPupHudControl, IBrush?>(nameof(PrimaryBrush));

    public static readonly StyledProperty<IBrush?> SecondaryBrushProperty =
        AvaloniaProperty.Register<PipPupHudControl, IBrush?>(nameof(SecondaryBrush));

    public static readonly StyledProperty<IBrush?> SurfaceBrushProperty =
        AvaloniaProperty.Register<PipPupHudControl, IBrush?>(nameof(SurfaceBrush));

    public static readonly StyledProperty<IBrush?> MutedBrushProperty =
        AvaloniaProperty.Register<PipPupHudControl, IBrush?>(nameof(MutedBrush));

    public static readonly StyledProperty<bool> IsSourceOkProperty =
        AvaloniaProperty.Register<PipPupHudControl, bool>(nameof(IsSourceOk), true);

    public static readonly StyledProperty<bool> IsDestinationOkProperty =
        AvaloniaProperty.Register<PipPupHudControl, bool>(nameof(IsDestinationOk), true);

    public static readonly StyledProperty<string> SubtitleTextProperty =
        AvaloniaProperty.Register<PipPupHudControl, string>(nameof(SubtitleText), "Bytey • Vault Pup");

    static PipPupHudControl()
    {
        AffectsRender<PipPupHudControl>(
            PrimaryBrushProperty,
            SecondaryBrushProperty,
            SurfaceBrushProperty,
            MutedBrushProperty,
            IsSourceOkProperty,
            IsDestinationOkProperty,
            SubtitleTextProperty);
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

    public IBrush? SurfaceBrush
    {
        get => GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    public IBrush? MutedBrush
    {
        get => GetValue(MutedBrushProperty);
        set => SetValue(MutedBrushProperty, value);
    }

    public bool IsSourceOk
    {
        get => GetValue(IsSourceOkProperty);
        set => SetValue(IsSourceOkProperty, value);
    }

    public bool IsDestinationOk
    {
        get => GetValue(IsDestinationOkProperty);
        set => SetValue(IsDestinationOkProperty, value);
    }

    public string SubtitleText
    {
        get => GetValue(SubtitleTextProperty);
        set => SetValue(SubtitleTextProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w < 160 || h < 120)
        {
            return;
        }

        var primary = PrimaryBrush ?? Brushes.LimeGreen;
        var secondary = SecondaryBrush ?? Brushes.DeepSkyBlue;
        var surface = SurfaceBrush ?? Brushes.Black;
        var muted = MutedBrush ?? Brushes.DarkSlateGray;

        var outlinePen = new Pen(primary, 2.2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

        var cx = w / 2.0;
        var cy = (h - 24.0) / 2.0 + 4.0;

        DrawConditionBar(context, cx - 18, cy - 52, 36, 5, primary, "HASH", true);
        DrawConditionBar(context, cx - 94, cy - 26, 40, 5, IsSourceOk ? primary : muted, "SRC", IsSourceOk);
        DrawConditionBar(context, cx + 54, cy - 26, 40, 5, IsDestinationOk ? primary : muted, "DST", IsDestinationOk);
        DrawConditionBar(context, cx - 18, cy + 4, 36, 5, primary, "VAULT", true);
        DrawConditionBar(context, cx - 94, cy + 28, 40, 5, primary, "STREAK", true);
        DrawConditionBar(context, cx + 54, cy + 28, 40, 5, secondary, "ARCH", true);

        context.DrawLine(outlinePen, new Point(cx - 18, cy + 22), new Point(cx - 32, cy + 10));

        var bodyGeom = new StreamGeometry();
        using (var ctx = bodyGeom.Open())
        {
            ctx.BeginFigure(new Point(cx - 14, cy + 6), true);
            ctx.LineTo(new Point(cx + 14, cy + 6));
            ctx.LineTo(new Point(cx + 18, cy + 36));
            ctx.LineTo(new Point(cx + 9, cy + 36));
            ctx.LineTo(new Point(cx + 6, cy + 22));
            ctx.LineTo(new Point(cx - 6, cy + 22));
            ctx.LineTo(new Point(cx - 9, cy + 36));
            ctx.LineTo(new Point(cx - 18, cy + 36));
            ctx.EndFigure(true);
        }
        context.DrawGeometry(surface, outlinePen, bodyGeom);

        context.DrawLine(outlinePen, new Point(cx - 15, cy + 12), new Point(cx - 30, cy + 4));
        context.DrawLine(outlinePen, new Point(cx + 15, cy + 12), new Point(cx + 30, cy + 4));

        var earL = new StreamGeometry();
        using (var ctx = earL.Open())
        {
            ctx.BeginFigure(new Point(cx - 14, cy - 26), true);
            ctx.LineTo(new Point(cx - 26, cy - 16));
            ctx.LineTo(new Point(cx - 24, cy - 2));
            ctx.LineTo(new Point(cx - 14, cy - 8));
            ctx.EndFigure(true);
        }

        var earR = new StreamGeometry();
        using (var ctx = earR.Open())
        {
            ctx.BeginFigure(new Point(cx + 14, cy - 26), true);
            ctx.LineTo(new Point(cx + 26, cy - 16));
            ctx.LineTo(new Point(cx + 24, cy - 2));
            ctx.LineTo(new Point(cx + 14, cy - 8));
            ctx.EndFigure(true);
        }

        context.DrawGeometry(surface, outlinePen, earL);
        context.DrawGeometry(surface, outlinePen, earR);

        context.DrawEllipse(surface, outlinePen, new Point(cx, cy - 18), 18, 16);

        context.DrawEllipse(primary, null, new Point(cx - 6, cy - 21), 2.3, 2.5);
        context.DrawEllipse(primary, null, new Point(cx + 6, cy - 21), 2.3, 2.5);

        var nose = new StreamGeometry();
        using (var ctx = nose.Open())
        {
            ctx.BeginFigure(new Point(cx - 3.5, cy - 15), true);
            ctx.LineTo(new Point(cx + 3.5, cy - 15));
            ctx.LineTo(new Point(cx, cy - 11.5));
            ctx.EndFigure(true);
        }
        context.DrawGeometry(primary, null, nose);

        context.DrawLine(outlinePen, new Point(cx - 4, cy - 9.5), new Point(cx, cy - 8));
        context.DrawLine(outlinePen, new Point(cx, cy - 8), new Point(cx + 4, cy - 9.5));

        var label = new FormattedText(
            SubtitleText ?? "Bytey",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(MonoFont, FontStyle.Normal, FontWeight.Bold),
            12.5,
            primary);

        context.DrawText(label, new Point(cx - label.Width / 2.0, h - label.Height - 2));
    }

    private static void DrawConditionBar(DrawingContext context, double x, double y, double w, double h, IBrush fill, string tag, bool active)
    {
        if (active)
        {
            context.FillRectangle(fill, new Rect(x, y, w, h));
        }
        else
        {
            context.DrawRectangle(null, new Pen(fill, 1.0), new Rect(x, y, w, h));
        }

        var label = new FormattedText(
            tag,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(MonoFont, FontStyle.Normal, FontWeight.Bold),
            9.0,
            fill);
        context.DrawText(label, new Point(x + (w - label.Width) / 2.0, y - 12));
    }
}
