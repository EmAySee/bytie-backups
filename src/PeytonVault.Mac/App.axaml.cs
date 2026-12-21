using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;
using PeytonVault.Mac.Services;
using PeytonVault.Mac.Theming;
using PeytonVault.Mac.ViewModels;

namespace PeytonVault.Mac;

public partial class App : Application
{
    private MainViewModel? _viewModel;
    private TrayIconService? _trayIconService;
    private DriveArrivalMonitor? _driveArrivalMonitor;
    private DispatcherTimer? _refreshTimer;
    private MainWindow? _mainWindow;
    private IClassicDesktopStyleApplicationLifetime? _desktop;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var configService = new VaultConfigService();
            var config = configService.LoadOrCreate();
            ThemeService.ApplyTheme(config.ThemeId);

            var driveProvider = DriveProviderFactory.Create(config);
            var historyService = new BackupHistoryService(configService.HistoryFilePath);
            var backupEngine = new BackupEngine(configService, historyService);

            _viewModel = new MainViewModel(
                configService,
                config,
                driveProvider,
                historyService,
                backupEngine);

            WindowIcon appIcon;
            try
            {
                appIcon = new WindowIcon(AssetLoader.Open(new Uri("avares://PeytonVault/Assets/PeytonVault.png")));
            }
            catch
            {
                appIcon = TrayIconService.CreateHealthIcon(_viewModel.HealthState, _viewModel.SelectedTheme);
            }

            _mainWindow = new MainWindow(_viewModel)
            {
                Icon = appIcon
            };

            desktop.MainWindow = _mainWindow;
            _trayIconService = new TrayIconService(_viewModel, ShowMainWindow, ExitApplication);
            _viewModel.AutoOpenRequested += (_, _) => Dispatcher.UIThread.Post(ShowMainWindow);
            _driveArrivalMonitor = new DriveArrivalMonitor(_viewModel.NotifyHardwareTopologyChanged);

            _refreshTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(30)
            };
            _refreshTimer.Tick += (_, _) => _viewModel?.RefreshAllState();
            _refreshTimer.Start();

            desktop.Exit += (_, _) => Cleanup();

            var startInTray = desktop.Args?.Any(arg =>
                string.Equals(arg, AutoStartService.TrayArgument, StringComparison.OrdinalIgnoreCase)) == true;

            if (!startInTray)
            {
                var splash = new SplashWindow(ShowMainWindow);
                splash.Show();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    private void ExitApplication()
    {
        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            _mainWindow.Close();
        }

        Cleanup();
        _desktop?.Shutdown();
    }

    private void Cleanup()
    {
        _refreshTimer?.Stop();
        _driveArrivalMonitor?.Dispose();
        _trayIconService?.Dispose();
        _viewModel?.Dispose();
    }
}
