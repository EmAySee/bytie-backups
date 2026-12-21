using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MediaColor = System.Windows.Media.Color;

namespace PeytonVault;

/// <summary>
/// Animated Pip-Boy CRT boot splash screen with version info and optional dithered portrait (peyton_splash.png).
/// </summary>
public partial class SplashWindow : Window
{
    private const double TotalDurationSeconds = 2.15;
    private readonly Action _onCompleted;
    private readonly DispatcherTimer _timer;
    private readonly DateTime _startedUtc;
    private bool _finished;
    private bool _fadingOut;

    public SplashWindow(Action onCompleted)
    {
        _onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));
        InitializeComponent();

        // Populate dynamic accent color for scan beam gradient if current theme provides PrimaryAccentBrush
        if (TryFindResource("PrimaryAccentBrush") is System.Windows.Media.SolidColorBrush accentBrush)
        {
            Resources["PrimaryAccentColor"] = accentBrush.Color;
        }
        else
        {
            Resources["PrimaryAccentColor"] = MediaColor.FromRgb(16, 185, 129);
        }

        PopulateAppMetadata();
        LoadOptionalPortrait();

        _startedUtc = DateTime.UtcNow;
        _timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(28)
        };
        _timer.Tick += OnAnimationTick;
        Loaded += (_, _) => _timer.Start();
    }

    private void PopulateAppMetadata()
    {
        var asm = Assembly.GetExecutingAssembly();
        var title = asm.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? "PeytonVault";
        var ver = asm.GetName().Version;
        var versionStr = ver is null ? "v1.0.0" : $"v{ver.Major}.{ver.Minor}.{ver.Build}";

        AppNameText.Text = title.ToUpperInvariant();
        VersionText.Text = versionStr;
    }

    private void LoadOptionalPortrait()
    {
        BitmapImage? portrait = null;

        var diskCandidate = Path.Combine(AppContext.BaseDirectory, "peyton_splash.png");
        if (File.Exists(diskCandidate))
        {
            portrait = TryDecodePng(diskCandidate);
        }

        if (portrait is null)
        {
            try
            {
                var uri = new Uri("pack://application:,,,/Assets/peyton_splash.png", UriKind.Absolute);
                var resource = System.Windows.Application.GetResourceStream(uri);
                if (resource is not null)
                {
                    using var stream = resource.Stream;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = stream;
                    bmp.EndInit();
                    bmp.Freeze();
                    portrait = bmp;
                }
            }
            catch
            {
                // Optional asset not present; keep Vault Pup HUD fallback.
            }
        }

        if (portrait is not null)
        {
            PortraitImage.Source = portrait;
            PortraitImage.Visibility = Visibility.Visible;
            PortraitPhosphorOverlay.Visibility = Visibility.Visible;
            FallbackPupHud.Visibility = Visibility.Collapsed;
            PortraitTagText.Text = "[ RESIDENT // PEYTON ]";
        }
    }

    private static BitmapImage? TryDecodePng(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = fs;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        var elapsed = (DateTime.UtcNow - _startedUtc).TotalSeconds;
        var rawProgress = Math.Clamp(elapsed / TotalDurationSeconds, 0.0, 1.0);

        // Smooth cubic ease-out progress for authentic boot feel
        var eased = 1.0 - Math.Pow(1.0 - rawProgress, 2.2);

        // Continuous CRT phosphor scan beam sweep
        var cycle = (elapsed % 1.35) / 1.35;
        ScanBeamTransform.Y = -50 + (cycle * (Height + 60));

        // Progress bar fill width
        var trackWidth = Math.Max(0, ProgressTrackBorder.ActualWidth - 6);
        ProgressFillBorder.Width = trackWidth * eased;
        var pct = (int)Math.Round(eased * 100);
        PercentLabel.Text = $"{pct}%";

        // Sequential boot lines
        BootLine1.Opacity = rawProgress >= 0.08 ? 1.0 : 0.0;
        BootLine2.Opacity = rawProgress >= 0.28 ? 1.0 : 0.0;
        BootLine3.Opacity = rawProgress >= 0.50 ? 1.0 : 0.0;
        BootLine4.Opacity = rawProgress >= 0.72 ? 1.0 : 0.0;
        BootLine5.Opacity = rawProgress >= 0.90 ? 1.0 : 0.0;

        StageLabel.Text = rawProgress switch
        {
            < 0.30 => "BOOTING PIP-VAULT SUBSYSTEMS...",
            < 0.60 => "VERIFYING XXHASH64 & DRIVE SERIALS...",
            < 0.90 => "LOADING SHARED LOGBOOK...",
            _ => "READY // CLICK OR WAIT TO ENTER VAULT"
        };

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

    private void SplashWindow_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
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
