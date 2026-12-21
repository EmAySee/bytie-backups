using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;

namespace PeytonVault.Tests;

public sealed class DriveProviderTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "PeytonVaultDriveTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void MockFolderDriveProvider_ReportsConnectedFreeBytesAndSupportsEjectAndReconnect()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();

        var provider = Assert.IsType<MockFolderDriveProvider>(DriveProviderFactory.Create(config));

        Assert.True(provider.IsSourceConnected);
        Assert.True(provider.IsDestinationConnected);
        Assert.True(provider.DestinationFreeBytes > 0);

        var stateChangedCount = 0;
        provider.StateChanged += (_, _) => stateChangedCount++;

        Assert.True(provider.EjectDestination());
        Assert.True(provider.IsSourceConnected);
        Assert.False(provider.IsDestinationConnected);
        Assert.Equal(0, provider.DestinationFreeBytes);
        Assert.Equal(1, stateChangedCount);

        // Toggle reconnects when either drive is disconnected
        provider.ToggleSimulatedConnection();
        Assert.True(provider.IsSourceConnected);
        Assert.True(provider.IsDestinationConnected);
        Assert.Equal(2, stateChangedCount);

        // Toggle again disconnects both
        provider.ToggleSimulatedConnection();
        Assert.False(provider.IsSourceConnected);
        Assert.False(provider.IsDestinationConnected);
        Assert.Equal(3, stateChangedCount);
    }

    [Fact]
    public void WindowsVolumeDriveProvider_StubReturnsDisconnectedSafely()
    {
        var config = new VaultConfig
        {
            UseMockDrives = false,
            SourceVolumeSerial = "1111-2222",
            DestinationVolumeSerial = "3333-4444"
        };

        var provider = Assert.IsType<WindowsVolumeDriveProvider>(DriveProviderFactory.Create(config));

        Assert.False(provider.IsSourceConnected);
        Assert.False(provider.IsDestinationConnected);
        Assert.Null(provider.SourceRootPath);
        Assert.Null(provider.DestinationRootPath);
        Assert.Equal(0, provider.DestinationFreeBytes);
        Assert.False(provider.EjectDestination());
    }

    [Fact]
    public void WindowsVolumeDriveProvider_ResolvesLiveDriveBySerial_CaseAndHyphenInsensitive()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        var serial = WindowsVolumeDriveProvider.TryGetVolumeSerial(systemRoot);
        Assert.False(string.IsNullOrWhiteSpace(serial));
        Assert.Matches("^[0-9A-F]{4}-[0-9A-F]{4}$", serial);

        var config = new VaultConfig
        {
            UseMockDrives = false,
            SourceVolumeSerial = serial!.Replace("-", string.Empty).ToLowerInvariant(),
            DestinationVolumeSerial = serial
        };

        var provider = new WindowsVolumeDriveProvider(config);

        Assert.True(provider.IsSourceConnected);
        Assert.True(provider.IsDestinationConnected);
        Assert.Equal(systemRoot, provider.SourceRootPath);
        Assert.Equal(systemRoot, provider.DestinationRootPath);
        Assert.True(provider.DestinationFreeBytes > 0);
    }

    [Theory]
    [InlineData("._Peyton.docx", true)]
    [InlineData(".VolumeIcon.ico", true)]
    [InlineData(".VolumeIcon.icns", true)]
    [InlineData("Autorun.inf", true)]
    [InlineData(".TemporaryItems", true)]
    [InlineData(".apdisk", true)]
    [InlineData("Homework.docx", false)]
    public void BackupEngine_IgnoresMacResourceForksAndDriveIconMetadata(string fileName, bool expectedIgnored)
    {
        Assert.Equal(expectedIgnored, PeytonVault.Core.Backup.BackupEngine.IsIgnoredName(fileName));
    }

    [Fact]
    public void SettingsViewModel_SavesSerials_And_MainViewModelSwitchesTabsCleanly()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var provider = DriveProviderFactory.Create(config);
        var historyService = new PeytonVault.Core.Backup.BackupHistoryService(configService.HistoryFilePath);
        var engine = new PeytonVault.Core.Backup.BackupEngine(configService, historyService);

        using var mainVm = new PeytonVault.ViewModels.MainViewModel(configService, config, provider, historyService, engine);

        Assert.True(mainVm.IsConsoleViewActive);
        Assert.False(mainVm.IsHistoryViewActive);
        Assert.False(mainVm.IsSettingsViewActive);

        mainVm.ShowSettingsViewCommand.Execute(null);
        Assert.True(mainVm.IsSettingsViewActive);
        Assert.False(mainVm.IsConsoleViewActive);
        Assert.False(mainVm.IsHistoryViewActive);
        Assert.False(mainVm.Settings.IsSourceLocked);
        Assert.True(mainVm.Settings.CanEditSource);

        // First-time selection + save locks Source
        mainVm.Settings.SourceVolumeSerial = "AAAA-BBBB";
        Assert.True(mainVm.Settings.SaveSourceBindingCommand.CanExecute(null));
        mainVm.Settings.SaveSourceBindingCommand.Execute(null);

        Assert.True(mainVm.Settings.IsSourceLocked);
        Assert.False(mainVm.Settings.CanEditSource);
        Assert.False(mainVm.Settings.SaveSourceBindingCommand.CanExecute(null));

        // Destination can still be set independently on first setup
        mainVm.Settings.DestinationVolumeSerial = "0135-D589";
        mainVm.Settings.SaveDestinationBindingCommand.Execute(null);
        Assert.True(mainVm.Settings.IsDestinationLocked);

        var reloaded = configService.LoadOrCreate();
        Assert.False(reloaded.UseMockDrives);
        Assert.Equal("AAAA-BBBB", reloaded.SourceVolumeSerial);
        Assert.Equal("0135-D589", reloaded.DestinationVolumeSerial);
        Assert.False(mainVm.UseMockDrives);

        // Multi-step safety interlock required to replace bound Source drive
        Assert.True(mainVm.Settings.BeginSourceRebindCommand.CanExecute(null));
        mainVm.Settings.BeginSourceRebindCommand.Execute(null);
        Assert.True(mainVm.Settings.IsSourceRebindPanelOpen);
        Assert.False(mainVm.Settings.UnlockSourceRebindCommand.CanExecute(null));

        mainVm.Settings.ConfirmSourceReplacementChecked = true;
        Assert.False(mainVm.Settings.UnlockSourceRebindCommand.CanExecute(null));

        mainVm.Settings.SourceRebindConfirmText = "change";
        Assert.True(mainVm.Settings.UnlockSourceRebindCommand.CanExecute(null));
        mainVm.Settings.UnlockSourceRebindCommand.Execute(null);

        Assert.False(mainVm.Settings.IsSourceLocked);
        Assert.True(mainVm.Settings.CanEditSource);
        Assert.False(mainVm.Settings.IsSourceRebindPanelOpen);

        mainVm.Settings.SourceVolumeSerial = "CCCC-DDDD";
        mainVm.Settings.SaveSourceBindingCommand.Execute(null);

        Assert.True(mainVm.Settings.IsSourceLocked);
        Assert.Equal("CCCC-DDDD", configService.LoadOrCreate().SourceVolumeSerial);

        mainVm.ShowConsoleViewCommand.Execute(null);
        Assert.True(mainVm.IsConsoleViewActive);
        Assert.False(mainVm.IsSettingsViewActive);
    }

    [Fact]
    public void MainViewModel_AutoOpenOnDrivePlugIn_FiresOnArrivalTransitionAndCanBeDisabled()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        config.UseMockDrives = false;
        Assert.True(config.AutoOpenOnDrivePlugIn);

        var stubProvider = new StubHardwareDriveProvider(_tempRoot);
        var historyService = new PeytonVault.Core.Backup.BackupHistoryService(configService.HistoryFilePath);
        var engine = new PeytonVault.Core.Backup.BackupEngine(configService, historyService);

        using var mainVm = new PeytonVault.ViewModels.MainViewModel(configService, config, stubProvider, historyService, engine);

        var autoOpenCount = 0;
        mainVm.AutoOpenRequested += (_, _) => autoOpenCount++;

        // Arrival while disconnected -> connected triggers auto-open once
        stubProvider.SetConnected(source: false, destination: true);
        mainVm.NotifyHardwareTopologyChanged(isArrival: true);
        Assert.Equal(1, autoOpenCount);

        // Repeated notification while already connected does not spam
        mainVm.NotifyHardwareTopologyChanged(isArrival: true);
        Assert.Equal(1, autoOpenCount);

        // Removal resets edge state, then disabling option prevents auto-open
        stubProvider.SetConnected(source: false, destination: false);
        mainVm.NotifyHardwareTopologyChanged(isArrival: false);
        mainVm.Settings.AutoOpenOnDrivePlugIn = false;

        Assert.False(configService.LoadOrCreate().AutoOpenOnDrivePlugIn);

        stubProvider.SetConnected(source: true, destination: true);
        mainVm.NotifyHardwareTopologyChanged(isArrival: true);
        Assert.Equal(1, autoOpenCount);
    }

    private sealed class StubHardwareDriveProvider(string tempRoot) : IDriveProvider
    {
        private bool _sourceConnected;
        private bool _destinationConnected;

        public string ProviderName => "Stub Hardware";
        public string? SourceRootPath => _sourceConnected ? Path.Combine(tempRoot, "Src") : null;
        public string? DestinationRootPath => _destinationConnected ? Path.Combine(tempRoot, "Dst") : null;
        public bool IsSourceConnected => _sourceConnected;
        public bool IsDestinationConnected => _destinationConnected;
        public long DestinationFreeBytes => _destinationConnected ? 10_000_000 : 0;

        public event EventHandler? StateChanged;

        public bool EjectDestination() => false;

        public void SetConnected(bool source, bool destination)
        {
            if (source)
            {
                Directory.CreateDirectory(Path.Combine(tempRoot, "Src"));
            }

            if (destination)
            {
                Directory.CreateDirectory(Path.Combine(tempRoot, "Dst"));
            }

            _sourceConnected = source;
            _destinationConnected = destination;
        }

        public void Refresh() => StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
