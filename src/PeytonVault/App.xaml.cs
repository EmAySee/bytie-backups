using System.Windows;
using System.Windows.Threading;
using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;
using PeytonVault.Services;
using PeytonVault.Theming;
using PeytonVault.ViewModels;

namespace PeytonVault;

public partial class App : System.Windows.Application
{
    private MainViewModel? _viewModel;
    private TrayIconService? _trayIconService;
    private DriveArrivalMonitor? _driveArrivalMonitor;
    private DispatcherTimer? _refreshTimer;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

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

        _mainWindow = new MainWindow(_viewModel);
        _trayIconService = new TrayIconService(_viewModel, ShowMainWindow, ExitApplication);
        _viewModel.AutoOpenRequested += (_, _) => Dispatcher.BeginInvoke(ShowMainWindow);
        _driveArrivalMonitor = new DriveArrivalMonitor(_viewModel.NotifyHardwareTopologyChanged, Dispatcher);

        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _refreshTimer.Tick += (_, _) => _viewModel?.RefreshAllState();
        _refreshTimer.Start();

        var startInTray = e.Args.Any(arg =>
            string.Equals(arg, AutoStartService.TrayArgument, StringComparison.OrdinalIgnoreCase));

        if (!startInTray)
        {
            var splash = new SplashWindow(ShowMainWindow);
            splash.Show();
        }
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
        _mainWindow.Focus();
    }

    private void ExitApplication()
    {
        _refreshTimer?.Stop();

        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            _mainWindow.Close();
        }

        _driveArrivalMonitor?.Dispose();
        _trayIconService?.Dispose();
        _viewModel?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _refreshTimer?.Stop();
        _driveArrivalMonitor?.Dispose();
        _trayIconService?.Dispose();
        _viewModel?.Dispose();
        base.OnExit(e);
    }
}
