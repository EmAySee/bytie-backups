using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;
using MediaSize = System.Windows.Size;

namespace PeytonVault.Controls;

/// <summary>
/// A precision architectural container with independently configurable 45-degree chamfered corners
/// instead of standard rounded rectangles.
/// </summary>
public class ChamferBorder : Decorator
{
    public static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(nameof(Background), typeof(MediaBrush), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(nameof(BorderBrush), typeof(MediaBrush), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(nameof(BorderThickness), typeof(double), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(nameof(Padding), typeof(Thickness), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(new Thickness(0), FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty CutTopLeftProperty =
        DependencyProperty.Register(nameof(CutTopLeft), typeof(double), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CutTopRightProperty =
        DependencyProperty.Register(nameof(CutTopRight), typeof(double), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CutBottomRightProperty =
        DependencyProperty.Register(nameof(CutBottomRight), typeof(double), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CutBottomLeftProperty =
        DependencyProperty.Register(nameof(CutBottomLeft), typeof(double), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AccentBarBrushProperty =
        DependencyProperty.Register(nameof(AccentBarBrush), typeof(MediaBrush), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AccentBarWidthProperty =
        DependencyProperty.Register(nameof(AccentBarWidth), typeof(double), typeof(ChamferBorder),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public MediaBrush? Background
    {
        get => (MediaBrush?)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public MediaBrush? BorderBrush
    {
        get => (MediaBrush?)GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public double BorderThickness
    {
        get => (double)GetValue(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public Thickness Padding
    {
        get => (Thickness)GetValue(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    public double CutTopLeft
    {
        get => (double)GetValue(CutTopLeftProperty);
        set => SetValue(CutTopLeftProperty, value);
    }

    public double CutTopRight
    {
        get => (double)GetValue(CutTopRightProperty);
        set => SetValue(CutTopRightProperty, value);
    }

    public double CutBottomRight
    {
        get => (double)GetValue(CutBottomRightProperty);
        set => SetValue(CutBottomRightProperty, value);
    }

    public double CutBottomLeft
    {
        get => (double)GetValue(CutBottomLeftProperty);
        set => SetValue(CutBottomLeftProperty, value);
    }

    public MediaBrush? AccentBarBrush
    {
        get => (MediaBrush?)GetValue(AccentBarBrushProperty);
        set => SetValue(AccentBarBrushProperty, value);
    }

    public double AccentBarWidth
    {
        get => (double)GetValue(AccentBarWidthProperty);
        set => SetValue(AccentBarWidthProperty, value);
    }

    protected override MediaSize MeasureOverride(MediaSize constraint)
    {
        var pad = Padding;
        var stroke = Math.Max(0, BorderThickness);
        var extraW = pad.Left + pad.Right + (stroke * 2);
        var extraH = pad.Top + pad.Bottom + (stroke * 2);

        if (Child is null)
        {
            return new MediaSize(extraW, extraH);
        }

        var childConstraint = new MediaSize(
            Math.Max(0, constraint.Width - extraW),
            Math.Max(0, constraint.Height - extraH));

        Child.Measure(childConstraint);
        return new MediaSize(Child.DesiredSize.Width + extraW, Child.DesiredSize.Height + extraH);
    }

    protected override MediaSize ArrangeOverride(MediaSize arrangeSize)
    {
        var pad = Padding;
        var stroke = Math.Max(0, BorderThickness);

        if (Child is not null)
        {
            var rect = new Rect(
                pad.Left + stroke,
                pad.Top + stroke,
                Math.Max(0, arrangeSize.Width - pad.Left - pad.Right - (stroke * 2)),
                Math.Max(0, arrangeSize.Height - pad.Top - pad.Bottom - (stroke * 2)));
            Child.Arrange(rect);
        }

        return arrangeSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var halfStroke = Math.Max(0, BorderThickness) / 2.0;
        var geometry = BuildChamferGeometry(w, h, halfStroke);

        if (Background is not null)
        {
            dc.DrawGeometry(Background, null, geometry);
        }

        if (AccentBarBrush is not null && AccentBarWidth > 0)
        {
            dc.PushClip(geometry);
            dc.DrawRectangle(AccentBarBrush, null, new Rect(0, 0, AccentBarWidth, h));
            dc.Pop();
        }

        if (BorderBrush is not null && BorderThickness > 0)
        {
            var pen = new MediaPen(BorderBrush, BorderThickness)
            {
                LineJoin = PenLineJoin.Miter
            };
            pen.Freeze();
            dc.DrawGeometry(null, pen, geometry);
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
            ctx.BeginFigure(new MediaPoint(left + tl, top), isFilled: true, isClosed: true);
            ctx.LineTo(new MediaPoint(right - tr, top), isStroked: true, isSmoothJoin: false);
            if (tr > 0) ctx.LineTo(new MediaPoint(right, top + tr), isStroked: true, isSmoothJoin: false);

            ctx.LineTo(new MediaPoint(right, bottom - br), isStroked: true, isSmoothJoin: false);
            if (br > 0) ctx.LineTo(new MediaPoint(right - br, bottom), isStroked: true, isSmoothJoin: false);

            ctx.LineTo(new MediaPoint(left + bl, bottom), isStroked: true, isSmoothJoin: false);
            if (bl > 0) ctx.LineTo(new MediaPoint(left, bottom - bl), isStroked: true, isSmoothJoin: false);

            ctx.LineTo(new MediaPoint(left, top + tl), isStroked: true, isSmoothJoin: false);
        }

        geom.Freeze();
        return geom;
    }
}
