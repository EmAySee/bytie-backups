using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using PeytonVault.Mac.Controls;

namespace PeytonVault.Mac;

/// <summary>
/// Animated Pip-Boy CRT boot splash screen with version info and optional dithered portrait (peyton_splash.png).
/// </summary>
public partial class SplashWindow : Window
{
    private const double TotalDurationSeconds = 2.15;
    private readonly Action _onCompleted;
    private readonly DispatcherTimer _timer;
    private readonly DateTime _startedUtc;
    private readonly TranslateTransform _scanTransform = new();
    private Bitmap? _loadedPortrait;
    private bool _finished;
    private bool _fadingOut;

    private TextBlock? _appNameText;
    private TextBlock? _versionText;
    private TextBlock? _platformBadgeText;
    private TextBlock? _portraitTagText;
    private PipPupHudControl? _fallbackPupHud;
    private Image? _portraitImage;
    private Border? _portraitPhosphorOverlay;
    private Border? _scanBeamBorder;
    private TextBlock? _bootLine1;
    private TextBlock? _bootLine2;
    private TextBlock? _bootLine3;
    private TextBlock? _bootLine4;
    private TextBlock? _bootLine5;
    private TextBlock? _stageLabel;
    private TextBlock? _percentLabel;
    private Border? _progressTrackBorder;
    private Border? _progressFillBorder;

    public SplashWindow() : this(() => { })
    {
    }

    public SplashWindow(Action onCompleted)
    {
        _onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));
        AvaloniaXamlLoader.Load(this);

        _appNameText = this.FindControl<TextBlock>("AppNameText");
        _versionText = this.FindControl<TextBlock>("VersionText");
        _platformBadgeText = this.FindControl<TextBlock>("PlatformBadgeText");
        _portraitTagText = this.FindControl<TextBlock>("PortraitTagText");
        _fallbackPupHud = this.FindControl<PipPupHudControl>("FallbackPupHud");
        _portraitImage = this.FindControl<Image>("PortraitImage");
        _portraitPhosphorOverlay = this.FindControl<Border>("PortraitPhosphorOverlay");
        _scanBeamBorder = this.FindControl<Border>("ScanBeamBorder");
        _bootLine1 = this.FindControl<TextBlock>("BootLine1");
        _bootLine2 = this.FindControl<TextBlock>("BootLine2");
        _bootLine3 = this.FindControl<TextBlock>("BootLine3");
        _bootLine4 = this.FindControl<TextBlock>("BootLine4");
        _bootLine5 = this.FindControl<TextBlock>("BootLine5");
        _stageLabel = this.FindControl<TextBlock>("StageLabel");
        _percentLabel = this.FindControl<TextBlock>("PercentLabel");
        _progressTrackBorder = this.FindControl<Border>("ProgressTrackBorder");
        _progressFillBorder = this.FindControl<Border>("ProgressFillBorder");

        if (_scanBeamBorder is not null)
        {
            _scanBeamBorder.RenderTransform = _scanTransform;
        }

        PopulateAppMetadata();
        LoadOptionalPortrait();

        _startedUtc = DateTime.UtcNow;
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(28)
        };
        _timer.Tick += OnAnimationTick;
        Opened += (_, _) => _timer.Start();
        Closed += (_, _) =>
        {
            if (_portraitImage is not null)
            {
                _portraitImage.Source = null;
            }

            _loadedPortrait?.Dispose();
            _loadedPortrait = null;
        };
    }

    private void PopulateAppMetadata()
    {
        var asm = Assembly.GetExecutingAssembly();
        var title = asm.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? "PeytonVault";
        var ver = asm.GetName().Version;
        var versionStr = ver is null ? "v1.0.0" : $"v{ver.Major}.{ver.Minor}.{ver.Build}";

        if (_appNameText is not null) _appNameText.Text = title.ToUpperInvariant();
        if (_versionText is not null) _versionText.Text = versionStr;
        if (_platformBadgeText is not null)
        {
            _platformBadgeText.Text = OperatingSystem.IsMacOS() ? "MAC // PIP-BOY EDITION" : "AVALONIA // PIP-BOY";
        }
    }

    private void LoadOptionalPortrait()
    {
        Bitmap? portrait = null;

        string[] diskCandidates =
        [
            Path.Combine(AppContext.BaseDirectory, "peyton_splash.png"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources", "peyton_splash.png"))
        ];

        foreach (var candidate in diskCandidates)
        {
            if (File.Exists(candidate))
            {
                try
                {
                    using var fs = new FileStream(candidate, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    portrait = new Bitmap(fs);
                    break;
                }
                catch
                {
                }
            }
        }

        if (portrait is null)
        {
            try
            {
                var uri = new Uri("avares://PeytonVault/Assets/peyton_splash.png");
                if (AssetLoader.Exists(uri))
                {
                    using var stream = AssetLoader.Open(uri);
                    portrait = new Bitmap(stream);
                }
            }
            catch
            {
            }
        }

        if (portrait is not null && _portraitImage is not null)
        {
            _loadedPortrait = portrait;
            _portraitImage.Source = portrait;
            _portraitImage.IsVisible = true;
            if (_portraitPhosphorOverlay is not null) _portraitPhosphorOverlay.IsVisible = true;
            if (_fallbackPupHud is not null) _fallbackPupHud.IsVisible = false;
            if (_portraitTagText is not null) _portraitTagText.Text = "[ RESIDENT // PEYTON ]";
        }
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        var elapsed = (DateTime.UtcNow - _startedUtc).TotalSeconds;
        var rawProgress = Math.Clamp(elapsed / TotalDurationSeconds, 0.0, 1.0);
        var eased = 1.0 - Math.Pow(1.0 - rawProgress, 2.2);

        var cycle = (elapsed % 1.35) / 1.35;
        _scanTransform.Y = -45 + (cycle * (Height + 55));

        if (_progressTrackBorder is not null && _progressFillBorder is not null)
        {
            var trackWidth = Math.Max(0, _progressTrackBorder.Bounds.Width - 6);
            _progressFillBorder.Width = trackWidth * eased;
        }

        if (_percentLabel is not null)
        {
            _percentLabel.Text = $"{(int)Math.Round(eased * 100)}%";
        }

        if (_bootLine1 is not null) _bootLine1.Opacity = rawProgress >= 0.08 ? 1.0 : 0.0;
        if (_bootLine2 is not null) _bootLine2.Opacity = rawProgress >= 0.28 ? 1.0 : 0.0;
        if (_bootLine3 is not null) _bootLine3.Opacity = rawProgress >= 0.50 ? 1.0 : 0.0;
        if (_bootLine4 is not null) _bootLine4.Opacity = rawProgress >= 0.72 ? 1.0 : 0.0;
        if (_bootLine5 is not null) _bootLine5.Opacity = rawProgress >= 0.90 ? 1.0 : 0.0;

        if (_stageLabel is not null)
        {
            _stageLabel.Text = rawProgress switch
            {
                < 0.30 => "BOOTING PIP-VAULT SUBSYSTEMS...",
                < 0.60 => "VERIFYING XXHASH64 & DRIVE SERIALS...",
                < 0.90 => "LOADING SHARED LOGBOOK...",
                _ => "READY // CLICK OR WAIT TO ENTER VAULT"
            };
        }

        if (elapsed >= TotalDurationSeconds + 0.22 && !_fadingOut)
        {
            _fadingOut = true;
        }

        if (_fadingOut)
        {
            Opacity = Math.Max(0, Opacity - 0.14);
            if (Opacity <= 0.05)
            {
                CompleteAndClose();
            }
        }
    }

    public void SplashWindow_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        CompleteAndClose();
    }

    private void CompleteAndClose()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        _timer.Stop();
        _timer.Tick -= OnAnimationTick;
        _onCompleted();
        Close();
    }
}
