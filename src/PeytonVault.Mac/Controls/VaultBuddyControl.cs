using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace PeytonVault.Mac.Controls;

/// <summary>
/// Interactive, theme-aware silly vector animation ("Bytey the Vault Gremlin") for macOS &amp; cross-platform desktop.
/// </summary>
public sealed class VaultBuddyControl : Control
{
    private static readonly string[] SyncQuips =
    [
        "Dogmeat mode: fetching every byte safely!",
        "Vault-Tec C.A.M.P. sync in progress...",
        "RobCo XxHash64 V.A.T.S. lasers locked on!",
        "Stashing old snapshots in Vault _Archive!",
        "Radroach? Nope — zero-error checksums!",
        "+100 Vault XP! Fetching like a very good boy!"
    ];

    public static readonly StyledProperty<bool> IsSyncingProperty =
        AvaloniaProperty.Register<VaultBuddyControl, bool>(nameof(IsSyncing));

    public static readonly StyledProperty<bool> IsCelebratingProperty =
        AvaloniaProperty.Register<VaultBuddyControl, bool>(nameof(IsCelebrating));

    public static readonly StyledProperty<IBrush?> PrimaryBrushProperty =
        AvaloniaProperty.Register<VaultBuddyControl, IBrush?>(nameof(PrimaryBrush));

    public static readonly StyledProperty<IBrush?> SecondaryBrushProperty =
        AvaloniaProperty.Register<VaultBuddyControl, IBrush?>(nameof(SecondaryBrush));

    public static readonly StyledProperty<IBrush?> SurfaceBrushProperty =
        AvaloniaProperty.Register<VaultBuddyControl, IBrush?>(nameof(SurfaceBrush));

    public static readonly StyledProperty<IBrush?> BorderBrushProperty =
        AvaloniaProperty.Register<VaultBuddyControl, IBrush?>(nameof(BorderBrush));

    public static readonly StyledProperty<IBrush?> TextBrushProperty =
        AvaloniaProperty.Register<VaultBuddyControl, IBrush?>(nameof(TextBrush));

    private readonly DispatcherTimer _timer;
    private double _phase;
    private double _boopRemainingSeconds;
    private int _boopCount;

    static VaultBuddyControl()
    {
        AffectsRender<VaultBuddyControl>(
            IsSyncingProperty,
            IsCelebratingProperty,
            PrimaryBrushProperty,
            SecondaryBrushProperty,
            SurfaceBrushProperty,
            BorderBrushProperty,
            TextBrushProperty);
    }

    public VaultBuddyControl()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(this, "Click Bytey to boop (or start a backup for full zoomies!)");

        _timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(24)
        };
        _timer.Tick += OnTick;

        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsSyncingProperty || e.Property == IsCelebratingProperty)
            {
                UpdateTimerCadence();
            }
        };

        AttachedToVisualTree += (_, _) => UpdateTimerCadence();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    public bool IsSyncing
    {
        get => GetValue(IsSyncingProperty);
        set => SetValue(IsSyncingProperty, value);
    }

    public bool IsCelebrating
    {
        get => GetValue(IsCelebratingProperty);
        set => SetValue(IsCelebratingProperty, value);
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

    public IBrush? BorderBrush
    {
        get => GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public IBrush? TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _boopRemainingSeconds = 1.6;
        _boopCount++;
        UpdateTimerCadence();
        InvalidateVisual();
    }

    private void UpdateTimerCadence()
    {
        if (VisualRoot is null)
        {
            _timer.Stop();
            return;
        }

        _timer.Interval = (IsSyncing || IsCelebrating || _boopRemainingSeconds > 0)
            ? TimeSpan.FromMilliseconds(22)
            : TimeSpan.FromMilliseconds(90);

        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var dt = _timer.Interval.TotalSeconds;
        _phase += dt;

        if (_boopRemainingSeconds > 0)
        {
            _boopRemainingSeconds = Math.Max(0, _boopRemainingSeconds - dt);
            if (_boopRemainingSeconds == 0)
            {
                UpdateTimerCadence();
            }
        }

        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w < 120 || h < 50)
        {
            return;
        }

        var primary = PrimaryBrush ?? Brushes.MediumSpringGreen;
        var secondary = SecondaryBrush ?? Brushes.DeepSkyBlue;
        var surface = SurfaceBrush ?? new SolidColorBrush(Color.FromRgb(28, 34, 43));
        var border = BorderBrush ?? new SolidColorBrush(Color.FromRgb(48, 54, 61));
        var text = TextBrush ?? Brushes.White;

        var borderPen = new Pen(border, 1.2);
        var primaryPen = new Pen(primary, 1.8);
        var secondaryPen = new Pen(secondary, 1.6);

        var groundY = h - 10;
        context.DrawLine(borderPen, new Point(10, groundY), new Point(w - 10, groundY));

        var wheelRadius = Math.Min(23, (h - 18) * 0.42);
        var wheelCenter = new Point(34, groundY - wheelRadius - 1);
        var wheelSpin = IsSyncing ? _phase * 9.0 : (IsCelebrating ? _phase * 3.0 : _phase * 0.4);

        for (var g = 0; g < 8; g++)
        {
            var ga = wheelSpin + (g * Math.PI / 4.0);
            var tx = wheelCenter.X + Math.Cos(ga) * (wheelRadius + 2);
            var ty = wheelCenter.Y + Math.Sin(ga) * (wheelRadius + 2);
            using (context.PushTransform(CreateRotationAround(ga * 180.0 / Math.PI, new Point(tx, ty))))
            {
                context.FillRectangle(primary, new Rect(tx - 2.2, ty - 2.6, 4.4, 5.2));
            }
        }

        context.DrawEllipse(surface, primaryPen, wheelCenter, wheelRadius, wheelRadius);

        for (var i = 0; i < 4; i++)
        {
            var angle = wheelSpin + (i * Math.PI / 4.0);
            var dx = Math.Cos(angle) * (wheelRadius - 2);
            var dy = Math.Sin(angle) * (wheelRadius - 2);
            context.DrawLine(borderPen,
                new Point(wheelCenter.X - dx, wheelCenter.Y - dy),
                new Point(wheelCenter.X + dx, wheelCenter.Y + dy));
        }

        var bounceY = IsSyncing
            ? -Math.Abs(Math.Sin(_phase * 14.0)) * 5.0
            : IsCelebrating
                ? -Math.Abs(Math.Sin(_phase * 10.0)) * 9.0
                : _boopRemainingSeconds > 0
                    ? -Math.Abs(Math.Sin(_phase * 16.0)) * 7.0
                    : Math.Sin(_phase * 2.2) * 1.5;

        var tilt = IsSyncing ? Math.Sin(_phase * 14.0) * 6.0 : (IsCelebrating ? Math.Sin(_phase * 8.0) * 10.0 : 0.0);
        var buddyCenter = new Point(wheelCenter.X, wheelCenter.Y + 2 + bounceY);

        using (context.PushTransform(CreateRotationAround(tilt, buddyCenter)))
        {
            DrawVaultPup(context, buddyCenter, primary, secondary, surface, text);
        }

        var chestWidth = 34.0;
        var chestHeight = 26.0;
        var chestX = w - chestWidth - 16;
        var chestChomp = IsSyncing ? Math.Abs(Math.Sin(_phase * 7.5)) : (IsCelebrating ? 0.5 : 0.0);
        var chestSquash = IsSyncing ? Math.Sin(_phase * 15.0) * 1.8 : 0.0;
        var chestBaseY = groundY - chestHeight + chestSquash;

        var chestRect = new Rect(chestX, chestBaseY + 7, chestWidth, chestHeight - 7);
        context.DrawRectangle(surface, secondaryPen, chestRect);
        context.FillRectangle(primary, new Rect(chestX + chestWidth * 0.4, chestBaseY + 12, 6, 6));

        var lidAngle = -chestChomp * 34.0;
        using (context.PushTransform(CreateRotationAround(lidAngle, new Point(chestX + chestWidth, chestBaseY + 7))))
        {
            context.DrawRectangle(primary, secondaryPen, new Rect(chestX - 1, chestBaseY, chestWidth + 2, 8));
        }

        if (IsSyncing)
        {
            var startX = wheelCenter.X + wheelRadius + 6;
            var endX = chestX + 8;
            for (var p = 0; p < 3; p++)
            {
                var progress = ((_phase * 0.95) + (p * 0.33)) % 1.0;
                var px = startX + (endX - startX) * progress;
                var arc = Math.Sin(progress * Math.PI) * (h * 0.34);
                var py = groundY - 18 - arc;
                var spin = progress * 360.0 + (p * 45.0);

                using (context.PushTransform(CreateRotationAround(spin, new Point(px, py))))
                {
                    context.DrawRectangle(p % 2 == 0 ? secondary : primary, borderPen, new Rect(px - 6, py - 4, 12, 9));
                    context.DrawLine(new Pen(surface, 1.2), new Point(px - 3, py), new Point(px + 3, py));
                }
            }
        }

        if (IsCelebrating || _boopRemainingSeconds > 0)
        {
            for (var c = 0; c < 8; c++)
            {
                var t = (_phase * 1.4 + c * 0.13) % 1.0;
                var cx = (chestX - 30) + Math.Sin(c * 2.1 + _phase * 3.0) * 45.0;
                var cy = groundY - 10 - (t * (h - 22));
                var brush = c % 2 == 0 ? primary : secondary;
                using (context.PushTransform(CreateRotationAround(_phase * 180 + c * 30, new Point(cx, cy))))
                {
                    context.FillRectangle(brush, new Rect(cx - 2.5, cy - 2.5, 5, 5));
                }
            }
        }

        var caption = GetActiveCaption();
        var formatted = new FormattedText(
            caption,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold),
            11.5,
            text);

        var textX = Math.Max(wheelCenter.X + wheelRadius + 14, (w - formatted.Width) / 2.0);
        var textY = IsSyncing ? 6.0 : (h - formatted.Height) / 2.0 - 4.0;
        if (textX + formatted.Width < chestX - 6)
        {
            context.DrawText(formatted, new Point(textX, Math.Max(4, textY)));
        }
    }

    private void DrawVaultPup(
        DrawingContext context,
        Point center,
        IBrush primary,
        IBrush secondary,
        IBrush surface,
        IBrush text)
    {
        var tailWag = IsSyncing ? Math.Sin(_phase * 22.0) * 6.0 : (IsCelebrating || _boopRemainingSeconds > 0 ? Math.Sin(_phase * 18.0) * 5.0 : Math.Sin(_phase * 4.0) * 2.5);
        context.DrawLine(
            new Pen(secondary, 3.2, lineCap: PenLineCap.Round),
            new Point(center.X - 11, center.Y + 4),
            new Point(center.X - 19, center.Y - 3 + tailWag));

        var earFlap = IsSyncing ? Math.Sin(_phase * 16.0) * 3.5 : (IsCelebrating ? Math.Sin(_phase * 12.0) * 4.0 : 0.0);
        var leftEar = new StreamGeometry();
        using (var ctx = leftEar.Open())
        {
            ctx.BeginFigure(new Point(center.X - 9, center.Y - 7), true);
            ctx.LineTo(new Point(center.X - 17, center.Y - 1 - earFlap));
            ctx.LineTo(new Point(center.X - 16, center.Y + 9 - earFlap));
            ctx.LineTo(new Point(center.X - 9, center.Y + 6));
            ctx.EndFigure(true);
        }

        var rightEar = new StreamGeometry();
        using (var ctx = rightEar.Open())
        {
            ctx.BeginFigure(new Point(center.X + 9, center.Y - 7), true);
            ctx.LineTo(new Point(center.X + 17, center.Y - 1 + earFlap));
            ctx.LineTo(new Point(center.X + 16, center.Y + 9 + earFlap));
            ctx.LineTo(new Point(center.X + 9, center.Y + 6));
            ctx.EndFigure(true);
        }

        context.DrawGeometry(secondary, null, leftEar);
        context.DrawGeometry(secondary, null, rightEar);
        context.DrawEllipse(primary, null, center, 13, 11);

        var bandana = new StreamGeometry();
        using (var ctx = bandana.Open())
        {
            ctx.BeginFigure(new Point(center.X - 8, center.Y + 8), true);
            ctx.LineTo(new Point(center.X + 8, center.Y + 8));
            ctx.LineTo(new Point(center.X, center.Y + 15));
            ctx.EndFigure(true);
        }
        context.DrawGeometry(secondary, null, bandana);

        if (IsSyncing)
        {
            var legOffset = Math.Sin(_phase * 24.0) * 5.0;
            context.DrawEllipse(secondary, null, new Point(center.X - 5 + legOffset, center.Y + 11), 3.5, 2.5);
            context.DrawEllipse(secondary, null, new Point(center.X + 5 - legOffset, center.Y + 11), 3.5, 2.5);
        }

        if (IsCelebrating)
        {
            context.FillRectangle(surface, new Rect(center.X - 10, center.Y - 5, 8, 5));
            context.FillRectangle(surface, new Rect(center.X + 2, center.Y - 5, 8, 5));
            context.DrawLine(new Pen(surface, 1.5), new Point(center.X - 2, center.Y - 3), new Point(center.X + 2, center.Y - 3));
        }
        else if (IsSyncing)
        {
            context.DrawEllipse(surface, new Pen(text, 1.2), new Point(center.X - 5, center.Y - 3), 4.0, 4.0);
            context.DrawEllipse(surface, new Pen(text, 1.2), new Point(center.X + 5, center.Y - 3), 4.0, 4.0);
            context.DrawEllipse(secondary, null, new Point(center.X - 4, center.Y - 3), 1.6, 1.6);
            context.DrawEllipse(secondary, null, new Point(center.X + 6, center.Y - 3), 1.6, 1.6);
        }
        else
        {
            var isBlinking = (_phase % 3.5) > 3.32;
            if (isBlinking)
            {
                var blinkPen = new Pen(surface, 1.8);
                context.DrawLine(blinkPen, new Point(center.X - 7, center.Y - 3), new Point(center.X - 3, center.Y - 3));
                context.DrawLine(blinkPen, new Point(center.X + 3, center.Y - 3), new Point(center.X + 7, center.Y - 3));
            }
            else
            {
                context.DrawEllipse(surface, null, new Point(center.X - 5, center.Y - 3), 2.4, 2.7);
                context.DrawEllipse(surface, null, new Point(center.X + 5, center.Y - 3), 2.4, 2.7);
            }
        }

        var nose = new StreamGeometry();
        using (var ctx = nose.Open())
        {
            ctx.BeginFigure(new Point(center.X - 3.2, center.Y + 0.5), true);
            ctx.LineTo(new Point(center.X + 3.2, center.Y + 0.5));
            ctx.LineTo(new Point(center.X, center.Y + 3.5));
            ctx.EndFigure(true);
        }
        context.DrawGeometry(surface, null, nose);

        if (IsSyncing || IsCelebrating || _boopRemainingSeconds > 0)
        {
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(244, 114, 182)), null, new Point(center.X, center.Y + 6.5), 2.3, 2.8);
        }

        var smilePen = new Pen(surface, 1.4);
        context.DrawLine(smilePen, new Point(center.X - 3.5, center.Y + 4.5), new Point(center.X, center.Y + 5.5));
        context.DrawLine(smilePen, new Point(center.X, center.Y + 5.5), new Point(center.X + 3.5, center.Y + 4.5));
    }

    private static Matrix CreateRotationAround(double angleDegrees, Point pivot)
    {
        var rad = angleDegrees * Math.PI / 180.0;
        return Matrix.CreateTranslation(-pivot.X, -pivot.Y)
            * Matrix.CreateRotation(rad)
            * Matrix.CreateTranslation(pivot.X, pivot.Y);
    }

    private string GetActiveCaption()
    {
        if (IsSyncing)
        {
            var idx = (int)(_phase / 1.8) % SyncQuips.Length;
            return SyncQuips[idx];
        }

        if (IsCelebrating)
        {
            return "VAULT-TEC APPROVED! Who's a good boy?!";
        }

        if (_boopRemainingSeconds > 0)
        {
            return (_boopCount % 3) switch
            {
                1 => "*boop!* Vault Pup Bytey is guarding your C.A.M.P.!",
                2 => "*happy tail wags* Ready for a Pip-Boy sync!",
                _ => "*arf!* Zero rads, 100% XxHash64 verified!"
            };
        }

        return "Vault Pup Bytey on watch (click to boop!)";
    }
}
