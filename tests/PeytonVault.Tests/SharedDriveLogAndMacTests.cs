using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;
using PeytonVault.Core.History;

namespace PeytonVault.Tests;

public sealed class SharedDriveLogAndMacTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "PeytonVaultSharedTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task SharedDriveLog_MergesRunsAcrossMacAndWindowsAndIsIgnoredBySyncAndTree()
    {
        var sharedDest = Path.Combine(_tempRoot, "ExternalDrive");
        var macSource = Path.Combine(_tempRoot, "MacSource");
        var winSource = Path.Combine(_tempRoot, "WinSource");
        var macAppData = Path.Combine(_tempRoot, "MacAppData");
        var winAppData = Path.Combine(_tempRoot, "WinAppData");

        Directory.CreateDirectory(sharedDest);
        Directory.CreateDirectory(macSource);
        Directory.CreateDirectory(winSource);
        File.WriteAllText(Path.Combine(macSource, "sketch.png"), "mac-art");
        File.WriteAllText(Path.Combine(winSource, "essay.txt"), "windows-essay");

        // 1. Mac runs backup first -> writes shared log on ExternalDrive\_PeytonVault\backup_history.json
        var macConfigSvc = new VaultConfigService(macAppData);
        var macConfig = macConfigSvc.LoadOrCreate();
        macConfig.MockSourcePath = macSource;
        macConfig.MockDestinationPath = sharedDest;
        macConfigSvc.Save(macConfig);

        var macHistorySvc = new BackupHistoryService(macConfigSvc.HistoryFilePath);
        var macTime = new FixedTimeProvider(new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero));
        var macEngine = new BackupEngine(macConfigSvc, macHistorySvc, macTime);
        var macSummary = await macEngine.RunBackupAsync(macConfig, new MockFolderDriveProvider(macConfig));

        Assert.Equal(BackupRunStatus.Completed, macSummary.Status);
        var sharedLogPath = BackupHistoryService.GetSharedHistoryFilePath(sharedDest);
        Assert.NotNull(sharedLogPath);
        Assert.True(File.Exists(sharedLogPath));

        // 2. Windows plugs in the SAME ExternalDrive -> SyncConfigWithDrive pulls Mac's run automatically
        var winConfigSvc = new VaultConfigService(winAppData);
        var winConfig = winConfigSvc.LoadOrCreate();
        winConfig.MockSourcePath = winSource;
        winConfig.MockDestinationPath = sharedDest;
        winConfigSvc.Save(winConfig);

        var winHistorySvc = new BackupHistoryService(winConfigSvc.HistoryFilePath);
        var mergedBeforeWinRun = winHistorySvc.SyncConfigWithDrive(
            winConfig,
            winConfigSvc,
            sharedDest,
            new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc));

        Assert.Single(mergedBeforeWinRun);
        Assert.Equal(macSummary.RunId, mergedBeforeWinRun[0].RunId);
        Assert.Equal(macTime.GetUtcNow().UtcDateTime, winConfig.LastBackupUtc);

        // 3. Windows runs its own backup -> shared log now holds BOTH runs and _PeytonVault was NOT archived!
        var winTime = new FixedTimeProvider(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero));
        var winEngine = new BackupEngine(winConfigSvc, winHistorySvc, winTime);
        var winSummary = await winEngine.RunBackupAsync(winConfig, new MockFolderDriveProvider(winConfig));

        Assert.Equal(BackupRunStatus.Completed, winSummary.Status);
        var allRunsOnDrive = winHistorySvc.LoadHistory(sharedDest);
        Assert.Equal(2, allRunsOnDrive.Count);
        Assert.Contains(allRunsOnDrive, r => r.RunId == macSummary.RunId);
        Assert.Contains(allRunsOnDrive, r => r.RunId == winSummary.RunId);
        Assert.True(File.Exists(sharedLogPath));

        // FileHistoryService must NOT treat _PeytonVault\backup_history.json as a user backed-up file
        var report = new FileHistoryService().BuildReport(sharedDest);
        Assert.DoesNotContain(report.RootNodes, n => n.Name == BackupEngine.MetadataRootFolderName);
    }

    [Fact]
    public void MacVolumeDriveProvider_ResolvesVolumesAndSupportsEject()
    {
        var fakeVolumes = Path.Combine(_tempRoot, "Volumes");
        var targetVol = Path.Combine(fakeVolumes, "PeytonBackup");
        var sourceDir = Path.Combine(_tempRoot, "MacHome");
        Directory.CreateDirectory(targetVol);
        Directory.CreateDirectory(sourceDir);

        var config = new VaultConfig
        {
            UseMockDrives = false,
            MacSourcePath = sourceDir,
            DestinationVolumeSerial = "PeytonBackup"
        };

        var provider = new MacVolumeDriveProvider(config, fakeVolumes);

        Assert.True(provider.IsSourceConnected);
        Assert.True(provider.IsDestinationConnected);
        Assert.Equal(sourceDir, provider.SourceRootPath);
        Assert.Equal(targetVol, provider.DestinationRootPath);
        Assert.True(provider.DestinationFreeBytes > 0);

        Assert.True(provider.EjectDestination());
        Assert.False(provider.IsDestinationConnected);

        provider.Refresh();
        Assert.True(provider.IsDestinationConnected);
    }

    [Fact]
    public void AutoStartService_WritesAndRemovesMacLaunchAgentPlistWithTrayArgument()
    {
        var launchAgentsDir = Path.Combine(_tempRoot, "LaunchAgents");
        var fakeMacExe = "/Applications/PeytonVault.app/Contents/MacOS/PeytonVault";

        var service = new AutoStartService(launchAgentsDir, () => fakeMacExe);

        Assert.True(service.EnableMacLaunchAgent());
        Assert.True(File.Exists(service.MacPlistPath));

        var content = File.ReadAllText(service.MacPlistPath);
        Assert.Contains(AutoStartService.MacPlistLabel, content);
        Assert.Contains("--tray", content);
        Assert.Contains("<key>RunAtLoad</key>", content);
        Assert.Contains("PeytonVault", content);

        Assert.True(service.DisableMacLaunchAgent());
        Assert.False(File.Exists(service.MacPlistPath));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
