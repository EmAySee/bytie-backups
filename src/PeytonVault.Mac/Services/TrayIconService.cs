using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Health;
using PeytonVault.Mac.Theming;
using PeytonVault.Mac.ViewModels;

namespace PeytonVault.Mac.Services;

/// <summary>
/// Cross-platform system tray / macOS menu bar icon service using Avalonia's native TrayIcon and PNG-rendered shield badges.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly MainViewModel _viewModel;
    private readonly Action _openWindowAction;
    private readonly Action _exitAction;
    private readonly TrayIcon _trayIcon;
    private readonly NativeMenuItem _backUpNowItem;
    private readonly NativeMenuItem _ejectItem;
    private readonly NativeMenuItem _snoozeItem;

    private VaultHealthState? _lastRenderedHealth;
    private VaultThemeId? _lastRenderedTheme;
    private bool _disposed;

    public TrayIconService(
        MainViewModel viewModel,
        Action openWindowAction,
        Action exitAction)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _openWindowAction = openWindowAction ?? throw new ArgumentNullException(nameof(openWindowAction));
        _exitAction = exitAction ?? throw new ArgumentNullException(nameof(exitAction));

        var openItem = new NativeMenuItem("Open Vault");
        openItem.Click += (_, _) => _openWindowAction();

        _backUpNowItem = new NativeMenuItem("Back Up Now");
        _backUpNowItem.Click += (_, _) =>
        {
            if (_viewModel.BackUpNowCommand.CanExecute(null))
            {
                _viewModel.BackUpNowCommand.Execute(null);
            }
        };

        _ejectItem = new NativeMenuItem("Safely Eject Destination");
        _ejectItem.Click += (_, _) =>
        {
            if (_viewModel.EjectDestinationCommand.CanExecute(null))
            {
                _viewModel.EjectDestinationCommand.Execute(null);
            }
        };

        _snoozeItem = new NativeMenuItem("Snooze 24 Hours");
        _snoozeItem.Click += (_, _) =>
        {
            if (_viewModel.Snooze24HoursCommand.CanExecute(null))
            {
                _viewModel.Snooze24HoursCommand.Execute(null);
            }
        };

        var exitItem = new NativeMenuItem("Exit");
        exitItem.Click += (_, _) => _exitAction();

        var menu = new NativeMenu();
        menu.Items.Add(openItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(_backUpNowItem);
        menu.Items.Add(_ejectItem);
        menu.Items.Add(_snoozeItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(exitItem);

        _trayIcon = new TrayIcon
        {
            Menu = menu,
            IsVisible = true
        };
        _trayIcon.Clicked += (_, _) => _openWindowAction();

        TrayIcon.SetIcons(Application.Current!, [_trayIcon]);

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SyncWithViewModel();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.HealthState)
            or nameof(MainViewModel.HealthBadgeText)
            or nameof(MainViewModel.LastBackupDisplay)
            or nameof(MainViewModel.IsSyncing)
            or nameof(MainViewModel.IsSourceConnected)
            or nameof(MainViewModel.IsDestinationConnected)
            or nameof(MainViewModel.SelectedTheme))
        {
            SyncWithViewModel();
        }
    }

    private void SyncWithViewModel()
    {
        if (_disposed)
        {
            return;
        }

        var theme = _viewModel.SelectedTheme;
        if (_lastRenderedHealth != _viewModel.HealthState || _lastRenderedTheme != theme.Id)
        {
            _lastRenderedHealth = _viewModel.HealthState;
            _lastRenderedTheme = theme.Id;
            _trayIcon.Icon = CreateHealthIcon(_viewModel.HealthState, theme);
        }

        _trayIcon.ToolTipText = $"PeytonVault — {_viewModel.HealthBadgeText} (Last: {_viewModel.LastBackupDisplay})";
        _backUpNowItem.IsEnabled = _viewModel.BackUpNowCommand.CanExecute(null);
        _ejectItem.IsEnabled = _viewModel.EjectDestinationCommand.CanExecute(null);
        _snoozeItem.IsEnabled = _viewModel.Snooze24HoursCommand.CanExecute(null);
    }

    public static WindowIcon CreateHealthIcon(VaultHealthState state, VaultTheme theme)
    {
        var accent = state switch
        {
            VaultHealthState.Healthy => Color.FromRgb(16, 185, 129),
            VaultHealthState.DueSoon => Color.FromRgb(245, 158, 11),
            VaultHealthState.Overdue => Color.FromRgb(239, 68, 68),
            VaultHealthState.Syncing => Color.FromRgb(56, 189, 248),
            VaultHealthState.Disconnected => Color.FromRgb(100, 116, 139),
            _ => Color.FromRgb(16, 185, 129)
        };

        var bg = theme.BgCard;
        const int size = 32;
        var pixels = new byte[size * size * 4];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = x - 15.5;
                var dy = y - 15.5;
                var distFromCenter = Math.Sqrt(dx * dx + dy * dy);

                // Outer Vault-Gear ring
                if (distFromCenter > 14.2)
                {
                    continue;
                }

                var onGearRing = distFromCenter >= 11.4;

                // Mini dog head + floppy ears silhouette in center
                var inHead = (dx * dx) / 36.0 + ((dy + 0.5) * (dy + 0.5)) / 30.0 <= 1.0;
                var inLeftEar = x >= 6 && x <= 10 && y >= 12 && y <= 20 && (y - 12) <= (10 - x) * 2 + 4;
                var inRightEar = x >= 21 && x <= 25 && y >= 12 && y <= 20 && (y - 12) <= (x - 21) * 2 + 4;
                var inEyeL = Math.Abs(x - 13) <= 1 && Math.Abs(y - 13) <= 1;
                var inEyeR = Math.Abs(x - 18) <= 1 && Math.Abs(y - 13) <= 1;
                var inNose = Math.Abs(x - 15.5) <= 1.5 && y >= 16 && y <= 18;

                var isAccent = onGearRing || ((inHead || inLeftEar || inRightEar) && !inEyeL && !inEyeR && !inNose);
                var pixelColor = isAccent ? accent : bg;
                var idx = (y * size + x) * 4;
                pixels[idx + 0] = pixelColor.B;
                pixels[idx + 1] = pixelColor.G;
                pixels[idx + 2] = pixelColor.R;
                pixels[idx + 3] = 255;
            }
        }

        using var wb = new WriteableBitmap(
            new PixelSize(size, size),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);

        using (var fb = wb.Lock())
        {
            Marshal.Copy(pixels, 0, fb.Address, pixels.Length);
        }

        using var ms = new MemoryStream();
        wb.Save(ms);
        ms.Position = 0;
        return new WindowIcon(ms);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _trayIcon.IsVisible = false;
        _trayIcon.Dispose();
    }
}
