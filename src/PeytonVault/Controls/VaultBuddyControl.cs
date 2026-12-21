using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using MediaFontFamily = System.Windows.Media.FontFamily;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;

namespace PeytonVault.Controls;

/// <summary>
/// Interactive, theme-aware silly vector animation ("Bytey the Vault Gremlin") that runs on a wheel
/// and yeets glowing file packets into a chomping Vault Chest during backups, with click-to-boop & victory dance.
/// </summary>
public sealed class VaultBuddyControl : FrameworkElement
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

    public static readonly DependencyProperty IsSyncingProperty =
        DependencyProperty.Register(nameof(IsSyncing), typeof(bool), typeof(VaultBuddyControl),
            new FrameworkPropertyMetadata(false, OnAnimationStateChanged));

    public static readonly DependencyProperty IsCelebratingProperty =
        DependencyProperty.Register(nameof(IsCelebrating), typeof(bool), typeof(VaultBuddyControl),
            new FrameworkPropertyMetadata(false, OnAnimationStateChanged));

    public static readonly DependencyProperty PrimaryBrushProperty =
        DependencyProperty.Register(nameof(PrimaryBrush), typeof(MediaBrush), typeof(VaultBuddyControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SecondaryBrushProperty =
        DependencyProperty.Register(nameof(SecondaryBrush), typeof(MediaBrush), typeof(VaultBuddyControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SurfaceBrushProperty =
        DependencyProperty.Register(nameof(SurfaceBrush), typeof(MediaBrush), typeof(VaultBuddyControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(nameof(BorderBrush), typeof(MediaBrush), typeof(VaultBuddyControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextBrushProperty =
        DependencyProperty.Register(nameof(TextBrush), typeof(MediaBrush), typeof(VaultBuddyControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly DispatcherTimer _timer;
    private double _phase;
    private double _boopRemainingSeconds;
    private int _boopCount;

    public VaultBuddyControl()
    {
        Cursor = System.Windows.Input.Cursors.Hand;
        ToolTip = "Click Bytey to boop (or start a backup for full zoomies!)";

        _timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(24) // ~42 fps
        };
        _timer.Tick += OnTick;

        Loaded += (_, _) => UpdateTimerCadence();
        Unloaded += (_, _) => _timer.Stop();
    }

    public bool IsSyncing
    {
        get => (bool)GetValue(IsSyncingProperty);
        set => SetValue(IsSyncingProperty, value);
    }

    public bool IsCelebrating
    {
        get => (bool)GetValue(IsCelebratingProperty);
        set => SetValue(IsCelebratingProperty, value);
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

    public MediaBrush? SurfaceBrush
    {
        get => (MediaBrush?)GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    public MediaBrush? BorderBrush
    {
        get => (MediaBrush?)GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public MediaBrush? TextBrush
    {
        get => (MediaBrush?)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _boopRemainingSeconds = 1.6;
        _boopCount++;
        UpdateTimerCadence();
        InvalidateVisual();
    }

    private static void OnAnimationStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is VaultBuddyControl ctrl)
        {
            ctrl.UpdateTimerCadence();
            ctrl.InvalidateVisual();
        }
    }

    private void UpdateTimerCadence()
    {
        if (!IsLoaded)
        {
            _timer.Stop();
            return;
        }

        if (IsSyncing || IsCelebrating || _boopRemainingSeconds > 0)
        {
            _timer.Interval = TimeSpan.FromMilliseconds(22);
        }
        else
        {
            // Light idle breathing/blinking cadence
            _timer.Interval = TimeSpan.FromMilliseconds(90);
        }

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

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 120 || h < 50)
        {
            return;
        }

        var primary = PrimaryBrush ?? MediaBrushes.MediumSpringGreen;
        var secondary = SecondaryBrush ?? MediaBrushes.DeepSkyBlue;
        var surface = SurfaceBrush ?? new SolidColorBrush(MediaColor.FromRgb(28, 34, 43));
        var border = BorderBrush ?? new SolidColorBrush(MediaColor.FromRgb(48, 54, 61));
        var text = TextBrush ?? MediaBrushes.White;

        var borderPen = new MediaPen(border, 1.2);
        var primaryPen = new MediaPen(primary, 1.8);
        var secondaryPen = new MediaPen(secondary, 1.6);
        borderPen.Freeze();
        primaryPen.Freeze();
        secondaryPen.Freeze();

        // Ground track line
        var groundY = h - 10;
        dc.DrawLine(borderPen, new MediaPoint(10, groundY), new MediaPoint(w - 10, groundY));

        // 1. Vault-Tec Gear Treadmill on the left
        var wheelRadius = Math.Min(23, (h - 18) * 0.42);
        var wheelCenter = new MediaPoint(34, groundY - wheelRadius - 1);
        var wheelSpin = IsSyncing ? _phase * 9.0 : (IsCelebrating ? _phase * 3.0 : _phase * 0.4);

        // Outer Vault-Gear cog teeth
        for (var g = 0; g < 8; g++)
        {
            var ga = wheelSpin + (g * Math.PI / 4.0);
            var tx = wheelCenter.X + Math.Cos(ga) * (wheelRadius + 2);
            var ty = wheelCenter.Y + Math.Sin(ga) * (wheelRadius + 2);
            dc.PushTransform(new RotateTransform(ga * 180.0 / Math.PI, tx, ty));
            dc.DrawRectangle(primary, null, new Rect(tx - 2.2, ty - 2.6, 4.4, 5.2));
            dc.Pop();
        }

        dc.DrawEllipse(surface, primaryPen, wheelCenter, wheelRadius, wheelRadius);

        for (var i = 0; i < 4; i++)
        {
            var angle = wheelSpin + (i * Math.PI / 4.0);
            var dx = Math.Cos(angle) * (wheelRadius - 2);
            var dy = Math.Sin(angle) * (wheelRadius - 2);
            dc.DrawLine(borderPen,
                new MediaPoint(wheelCenter.X - dx, wheelCenter.Y - dy),
                new MediaPoint(wheelCenter.X + dx, wheelCenter.Y + dy));
        }

        // 2. Bytey the Vault Pup inside/around the wheel
        var bounceY = IsSyncing
            ? -Math.Abs(Math.Sin(_phase * 14.0)) * 5.0
            : IsCelebrating
                ? -Math.Abs(Math.Sin(_phase * 10.0)) * 9.0
                : _boopRemainingSeconds > 0
                    ? -Math.Abs(Math.Sin(_phase * 16.0)) * 7.0
                    : Math.Sin(_phase * 2.2) * 1.5;

        var tilt = IsSyncing ? Math.Sin(_phase * 14.0) * 6.0 : (IsCelebrating ? Math.Sin(_phase * 8.0) * 10.0 : 0.0);
        var buddyCenter = new MediaPoint(wheelCenter.X, wheelCenter.Y + 2 + bounceY);

        dc.PushTransform(new RotateTransform(tilt, buddyCenter.X, buddyCenter.Y));
        DrawVaultPup(dc, buddyCenter, primary, secondary, surface, text);
        dc.Pop();

        // 3. Vault Chest on the right
        var chestWidth = 34.0;
        var chestHeight = 26.0;
        var chestX = w - chestWidth - 16;
        var chestChomp = IsSyncing ? Math.Abs(Math.Sin(_phase * 7.5)) : (IsCelebrating ? 0.5 : 0.0);
        var chestSquash = IsSyncing ? Math.Sin(_phase * 15.0) * 1.8 : 0.0;
        var chestBaseY = groundY - chestHeight + chestSquash;

        // Chest body
        var chestRect = new Rect(chestX, chestBaseY + 7, chestWidth, chestHeight - 7);
        dc.DrawRectangle(surface, secondaryPen, chestRect);
        dc.DrawRectangle(primary, null, new Rect(chestX + chestWidth * 0.4, chestBaseY + 12, 6, 6));

        // Articulated chomping lid
        var lidAngle = -chestChomp * 34.0;
        dc.PushTransform(new RotateTransform(lidAngle, chestX + chestWidth, chestBaseY + 7));
        dc.DrawRectangle(primary, secondaryPen, new Rect(chestX - 1, chestBaseY, chestWidth + 2, 8));
        dc.Pop();

        // 4. Flying file packets during Syncing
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

                dc.PushTransform(new RotateTransform(spin, px, py));
                dc.DrawRectangle(p % 2 == 0 ? secondary : primary, borderPen, new Rect(px - 6, py - 4, 12, 9));
                dc.DrawLine(new MediaPen(surface, 1.2), new MediaPoint(px - 3, py), new MediaPoint(px + 3, py));
                dc.Pop();
            }
        }

        // 5. Confetti burst during Celebration or Boop
        if (IsCelebrating || _boopRemainingSeconds > 0)
        {
            for (var c = 0; c < 8; c++)
            {
                var t = (_phase * 1.4 + c * 0.13) % 1.0;
                var cx = (chestX - 30) + Math.Sin(c * 2.1 + _phase * 3.0) * 45.0;
                var cy = groundY - 10 - (t * (h - 22));
                var brush = c % 2 == 0 ? primary : secondary;
                dc.PushTransform(new RotateTransform(_phase * 180 + c * 30, cx, cy));
                dc.DrawRectangle(brush, null, new Rect(cx - 2.5, cy - 2.5, 5, 5));
                dc.Pop();
            }
        }

        // 6. Silly Caption / Quip in the center lane
        var caption = GetActiveCaption();
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var formatted = new FormattedText(
            caption,
            CultureInfo.CurrentCulture,
            System.Windows.FlowDirection.LeftToRight,
            new Typeface(new MediaFontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            11.5,
            text,
            dpi);

        var textX = Math.Max(wheelCenter.X + wheelRadius + 14, (w - formatted.Width) / 2.0);
        var textY = IsSyncing ? 6.0 : (h - formatted.Height) / 2.0 - 4.0;
        if (textX + formatted.Width < chestX - 6)
        {
            dc.DrawText(formatted, new MediaPoint(textX, Math.Max(4, textY)));
        }
    }

    private void DrawVaultPup(
        DrawingContext dc,
        MediaPoint center,
        MediaBrush primary,
        MediaBrush secondary,
        MediaBrush surface,
        MediaBrush text)
    {
        // Happy wagging puppy tail
        var tailWag = IsSyncing ? Math.Sin(_phase * 22.0) * 6.0 : (IsCelebrating || _boopRemainingSeconds > 0 ? Math.Sin(_phase * 18.0) * 5.0 : Math.Sin(_phase * 4.0) * 2.5);
        var tailPen = new MediaPen(secondary, 3.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(tailPen,
            new MediaPoint(center.X - 11, center.Y + 4),
            new MediaPoint(center.X - 19, center.Y - 3 + tailWag));

        // Floppy bouncing dog ears hanging down on both sides
        var earFlap = IsSyncing ? Math.Sin(_phase * 16.0) * 3.5 : (IsCelebrating ? Math.Sin(_phase * 12.0) * 4.0 : 0.0);
        var leftEar = new StreamGeometry();
        using (var ctx = leftEar.Open())
        {
            ctx.BeginFigure(new MediaPoint(center.X - 9, center.Y - 7), true, true);
            ctx.LineTo(new MediaPoint(center.X - 17, center.Y - 1 - earFlap), true, false);
            ctx.LineTo(new MediaPoint(center.X - 16, center.Y + 9 - earFlap), true, false);
            ctx.LineTo(new MediaPoint(center.X - 9, center.Y + 6), true, false);
        }
        leftEar.Freeze();

        var rightEar = new StreamGeometry();
        using (var ctx = rightEar.Open())
        {
            ctx.BeginFigure(new MediaPoint(center.X + 9, center.Y - 7), true, true);
            ctx.LineTo(new MediaPoint(center.X + 17, center.Y - 1 + earFlap), true, false);
            ctx.LineTo(new MediaPoint(center.X + 16, center.Y + 9 + earFlap), true, false);
            ctx.LineTo(new MediaPoint(center.X + 9, center.Y + 6), true, false);
        }
        rightEar.Freeze();

        dc.DrawGeometry(secondary, null, leftEar);
        dc.DrawGeometry(secondary, null, rightEar);

        // Chubby pup head
        dc.DrawEllipse(primary, null, center, 13, 11);

        // Dogmeat Bandana at collar
        var bandana = new StreamGeometry();
        using (var ctx = bandana.Open())
        {
            ctx.BeginFigure(new MediaPoint(center.X - 8, center.Y + 8), true, true);
            ctx.LineTo(new MediaPoint(center.X + 8, center.Y + 8), true, false);
            ctx.LineTo(new MediaPoint(center.X, center.Y + 15), true, false);
        }
        bandana.Freeze();
        dc.DrawGeometry(secondary, null, bandana);

        // Running little paws when syncing
        if (IsSyncing)
        {
            var legOffset = Math.Sin(_phase * 24.0) * 5.0;
            dc.DrawEllipse(secondary, null, new MediaPoint(center.X - 5 + legOffset, center.Y + 11), 3.5, 2.5);
            dc.DrawEllipse(secondary, null, new MediaPoint(center.X + 5 - legOffset, center.Y + 11), 3.5, 2.5);
        }

        // Face expression
        if (IsCelebrating)
        {
            // Cool Victory Sunglasses
            dc.DrawRectangle(surface, null, new Rect(center.X - 10, center.Y - 5, 8, 5));
            dc.DrawRectangle(surface, null, new Rect(center.X + 2, center.Y - 5, 8, 5));
            dc.DrawLine(new MediaPen(surface, 1.5), new MediaPoint(center.X - 2, center.Y - 3), new MediaPoint(center.X + 2, center.Y - 3));
        }
        else if (IsSyncing)
        {
            // Hyper-focused turbo goggles
            dc.DrawEllipse(surface, new MediaPen(text, 1.2), new MediaPoint(center.X - 5, center.Y - 3), 4.0, 4.0);
            dc.DrawEllipse(surface, new MediaPen(text, 1.2), new MediaPoint(center.X + 5, center.Y - 3), 4.0, 4.0);
            dc.DrawEllipse(secondary, null, new MediaPoint(center.X - 4, center.Y - 3), 1.6, 1.6);
            dc.DrawEllipse(secondary, null, new MediaPoint(center.X + 6, center.Y - 3), 1.6, 1.6);
        }
        else
        {
            // Cute blinking puppy eyes
            var isBlinking = (_phase % 3.5) > 3.32;
            if (isBlinking)
            {
                var blinkPen = new MediaPen(surface, 1.8);
                dc.DrawLine(blinkPen, new MediaPoint(center.X - 7, center.Y - 3), new MediaPoint(center.X - 3, center.Y - 3));
                dc.DrawLine(blinkPen, new MediaPoint(center.X + 3, center.Y - 3), new MediaPoint(center.X + 7, center.Y - 3));
            }
            else
            {
                dc.DrawEllipse(surface, null, new MediaPoint(center.X - 5, center.Y - 3), 2.4, 2.7);
                dc.DrawEllipse(surface, null, new MediaPoint(center.X + 5, center.Y - 3), 2.4, 2.7);
            }
        }

        // Cute triangular pup nose + happy blep tongue
        var nose = new StreamGeometry();
        using (var ctx = nose.Open())
        {
            ctx.BeginFigure(new MediaPoint(center.X - 3.2, center.Y + 0.5), true, true);
            ctx.LineTo(new MediaPoint(center.X + 3.2, center.Y + 0.5), true, false);
            ctx.LineTo(new MediaPoint(center.X, center.Y + 3.5), true, false);
        }
        nose.Freeze();
        dc.DrawGeometry(surface, null, nose);

        if (IsSyncing || IsCelebrating || _boopRemainingSeconds > 0)
        {
            var tongueBrush = new SolidColorBrush(MediaColor.FromRgb(244, 114, 182));
            tongueBrush.Freeze();
            dc.DrawEllipse(tongueBrush, null, new MediaPoint(center.X, center.Y + 6.5), 2.3, 2.8);
        }

        var smilePen = new MediaPen(surface, 1.4);
        dc.DrawLine(smilePen, new MediaPoint(center.X - 3.5, center.Y + 4.5), new MediaPoint(center.X, center.Y + 5.5));
        dc.DrawLine(smilePen, new MediaPoint(center.X, center.Y + 5.5), new MediaPoint(center.X + 3.5, center.Y + 4.5));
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
