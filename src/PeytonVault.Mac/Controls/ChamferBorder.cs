using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PeytonVault.Mac.Controls;

/// <summary>
/// Precision architectural container with independently configurable 45-degree chamfered corners.
/// </summary>
public class ChamferBorder : Decorator
{
    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        AvaloniaProperty.Register<ChamferBorder, IBrush?>(nameof(Background));

    public static readonly StyledProperty<IBrush?> BorderBrushProperty =
        AvaloniaProperty.Register<ChamferBorder, IBrush?>(nameof(BorderBrush));

    public static readonly StyledProperty<double> BorderThicknessProperty =
        AvaloniaProperty.Register<ChamferBorder, double>(nameof(BorderThickness), 1.0);

    public static readonly StyledProperty<double> CutTopLeftProperty =
        AvaloniaProperty.Register<ChamferBorder, double>(nameof(CutTopLeft));

    public static readonly StyledProperty<double> CutTopRightProperty =
        AvaloniaProperty.Register<ChamferBorder, double>(nameof(CutTopRight));

    public static readonly StyledProperty<double> CutBottomRightProperty =
        AvaloniaProperty.Register<ChamferBorder, double>(nameof(CutBottomRight));

    public static readonly StyledProperty<double> CutBottomLeftProperty =
        AvaloniaProperty.Register<ChamferBorder, double>(nameof(CutBottomLeft));

    public static readonly StyledProperty<IBrush?> AccentBarBrushProperty =
        AvaloniaProperty.Register<ChamferBorder, IBrush?>(nameof(AccentBarBrush));

    public static readonly StyledProperty<double> AccentBarWidthProperty =
        AvaloniaProperty.Register<ChamferBorder, double>(nameof(AccentBarWidth));

    static ChamferBorder()
    {
        AffectsRender<ChamferBorder>(
            BackgroundProperty,
            BorderBrushProperty,
            BorderThicknessProperty,
            CutTopLeftProperty,
            CutTopRightProperty,
            CutBottomRightProperty,
            CutBottomLeftProperty,
            AccentBarBrushProperty,
            AccentBarWidthProperty);
        AffectsMeasure<ChamferBorder>(BorderThicknessProperty);
    }

    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public IBrush? BorderBrush
    {
        get => GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public double BorderThickness
    {
        get => GetValue(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public double CutTopLeft
    {
        get => GetValue(CutTopLeftProperty);
        set => SetValue(CutTopLeftProperty, value);
    }

    public double CutTopRight
    {
        get => GetValue(CutTopRightProperty);
        set => SetValue(CutTopRightProperty, value);
    }

    public double CutBottomRight
    {
        get => GetValue(CutBottomRightProperty);
        set => SetValue(CutBottomRightProperty, value);
    }

    public double CutBottomLeft
    {
        get => GetValue(CutBottomLeftProperty);
        set => SetValue(CutBottomLeftProperty, value);
    }

    public IBrush? AccentBarBrush
    {
        get => GetValue(AccentBarBrushProperty);
        set => SetValue(AccentBarBrushProperty, value);
    }

    public double AccentBarWidth
    {
        get => GetValue(AccentBarWidthProperty);
        set => SetValue(AccentBarWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var pad = Padding;
        var stroke = Math.Max(0, BorderThickness);
        var extraW = pad.Left + pad.Right + (stroke * 2);
        var extraH = pad.Top + pad.Bottom + (stroke * 2);

        if (Child is null)
        {
            return new Size(extraW, extraH);
        }

        var childAvailable = new Size(
            Math.Max(0, availableSize.Width - extraW),
            Math.Max(0, availableSize.Height - extraH));

        Child.Measure(childAvailable);
        return new Size(Child.DesiredSize.Width + extraW, Child.DesiredSize.Height + extraH);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var pad = Padding;
        var stroke = Math.Max(0, BorderThickness);

        if (Child is not null)
        {
            var rect = new Rect(
                pad.Left + stroke,
                pad.Top + stroke,
                Math.Max(0, finalSize.Width - pad.Left - pad.Right - (stroke * 2)),
                Math.Max(0, finalSize.Height - pad.Top - pad.Bottom - (stroke * 2)));
            Child.Arrange(rect);
        }

        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var halfStroke = Math.Max(0, BorderThickness) / 2.0;
        var geometry = BuildChamferGeometry(w, h, halfStroke);

        if (Background is not null)
        {
            context.DrawGeometry(Background, null, geometry);
        }

        if (AccentBarBrush is not null && AccentBarWidth > 0)
        {
            using (context.PushGeometryClip(geometry))
            {
                context.FillRectangle(AccentBarBrush, new Rect(0, 0, AccentBarWidth, h));
            }
        }

        if (BorderBrush is not null && BorderThickness > 0)
        {
            var pen = new Pen(BorderBrush, BorderThickness, lineJoin: PenLineJoin.Miter);
            context.DrawGeometry(null, pen, geometry);
        }
    }

    private StreamGeometry BuildChamferGeometry(double width, double height, double inset)
    {
        var left = inset;
        var top = inset;
        var right = Math.Max(left, width - inset);
        var bottom = Math.Max(top, height - inset);

        var maxCutX = (right - left) / 2.0;
        var maxCutY = (bottom - top) / 2.0;
        var maxCut = Math.Min(maxCutX, maxCutY);

        var tl = Math.Clamp(CutTopLeft, 0, maxCut);
        var tr = Math.Clamp(CutTopRight, 0, maxCut);
        var br = Math.Clamp(CutBottomRight, 0, maxCut);
        var bl = Math.Clamp(CutBottomLeft, 0, maxCut);

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(left + tl, top), isFilled: true);
            ctx.LineTo(new Point(right - tr, top));
            if (tr > 0) ctx.LineTo(new Point(right, top + tr));

            ctx.LineTo(new Point(right, bottom - br));
            if (br > 0) ctx.LineTo(new Point(right - br, bottom));

            ctx.LineTo(new Point(left + bl, bottom));
            if (bl > 0) ctx.LineTo(new Point(left, bottom - bl));

            ctx.LineTo(new Point(left, top + tl));
            ctx.EndFigure(isClosed: true);
        }

        return geom;
    }
}
