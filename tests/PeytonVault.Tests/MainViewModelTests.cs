using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;
using PeytonVault.Core.Health;
using PeytonVault.Theming;
using PeytonVault.ViewModels;

namespace PeytonVault.Tests;

public sealed class MainViewModelTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "PeytonVaultVmTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task BackUpNow_Snooze_Eject_And_ToggleMockConnection_UpdateObservableState()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var driveProvider = new MockFolderDriveProvider(config);
        var historyService = new BackupHistoryService(configService.HistoryFilePath);
        var engine = new BackupEngine(configService, historyService);

        File.WriteAllText(Path.Combine(config.MockSourcePath, "alpha.txt"), "alpha");

        using var vm = new MainViewModel(configService, config, driveProvider, historyService, engine);

        Assert.Equal(VaultHealthState.Overdue, vm.HealthState);
        Assert.True(vm.BackUpNowCommand.CanExecute(null));

        await vm.BackUpNowCommand.ExecuteAsync();

        Assert.Equal(VaultHealthState.Healthy, vm.HealthState);
        Assert.Equal(1, vm.TotalProtectedFiles);
        Assert.Equal("1 run", vm.StreakDisplay);
        Assert.Single(vm.RecentRuns);
        Assert.Equal(VerificationBannerTone.Success, vm.VerificationTone);

        // Safe eject moves destination offline
        vm.EjectDestinationCommand.Execute(null);
        Assert.False(vm.IsDestinationConnected);
        Assert.Equal(VaultHealthState.Disconnected, vm.HealthState);
        Assert.False(vm.BackUpNowCommand.CanExecute(null));

        // Simulate Reconnect brings both drives back online
        vm.ToggleMockConnectionCommand.Execute(null);
        Assert.True(vm.IsSourceConnected);
        Assert.True(vm.IsDestinationConnected);
        Assert.Equal(VaultHealthState.Healthy, vm.HealthState);

        // Snooze 24h updates config
        vm.Snooze24HoursCommand.Execute(null);
        Assert.NotNull(config.SnoozedUntilUtc);
        Assert.True(config.SnoozedUntilUtc > DateTime.UtcNow.AddHours(23));

        // Selecting a theme updates config and persists it
        Assert.Equal(5, vm.AvailableThemes.Count);
        var amethyst = ThemeService.GetTheme(VaultThemeId.AmethystDusk);
        vm.SelectThemeCommand.Execute(amethyst);
        Assert.Equal(VaultThemeId.AmethystDusk, config.ThemeId);
        Assert.Equal(VaultThemeId.AmethystDusk, configService.LoadOrCreate().ThemeId);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
