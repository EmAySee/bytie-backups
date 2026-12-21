using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;
using PeytonVault.Core.Health;

namespace PeytonVault.Tests;

public sealed class VaultHealthServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "PeytonVaultHealthTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void EvaluateHealth_CoversAllFiveStates()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var provider = new MockFolderDriveProvider(config);
        var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

        // 1. Syncing takes top priority
        Assert.Equal(VaultHealthState.Syncing, VaultHealthService.EvaluateHealth(config, provider, isSyncing: true, now));

        // 2. Never backed up -> Overdue
        Assert.Equal(VaultHealthState.Overdue, VaultHealthService.EvaluateHealth(config, provider, isSyncing: false, now));

        // 3. Snoozed -> Healthy
        config.SnoozedUntilUtc = now.AddHours(12);
        Assert.Equal(VaultHealthState.Healthy, VaultHealthService.EvaluateHealth(config, provider, isSyncing: false, now));
        config.SnoozedUntilUtc = null;

        // 4. Recent backup -> Healthy
        config.LastBackupUtc = now.AddDays(-2);
        Assert.Equal(VaultHealthState.Healthy, VaultHealthService.EvaluateHealth(config, provider, isSyncing: false, now));

        // 5. Within 1 day of 7-day interval -> DueSoon
        config.LastBackupUtc = now.AddDays(-6.2);
        Assert.Equal(VaultHealthState.DueSoon, VaultHealthService.EvaluateHealth(config, provider, isSyncing: false, now));

        // 6. Past 7-day interval -> Overdue
        config.LastBackupUtc = now.AddDays(-7.1);
        Assert.Equal(VaultHealthState.Overdue, VaultHealthService.EvaluateHealth(config, provider, isSyncing: false, now));

        // 7. Disconnected drive -> Disconnected
        provider.EjectDestination();
        Assert.Equal(VaultHealthState.Disconnected, VaultHealthService.EvaluateHealth(config, provider, isSyncing: false, now));
    }

    [Fact]
    public void CalculateOnTimeStreak_CountsConsecutiveOnTimeRuns()
    {
        var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        var history = new List<BackupRunSummary>
        {
            new() { Status = BackupRunStatus.Completed, CompletedUtc = now.AddDays(-25) },
            new() { Status = BackupRunStatus.Completed, CompletedUtc = now.AddDays(-12) }, // gap 13d > 7d -> breaks before here
            new() { Status = BackupRunStatus.Completed, CompletedUtc = now.AddDays(-6) },
            new() { Status = BackupRunStatus.Failed, CompletedUtc = now.AddDays(-4) },
            new() { Status = BackupRunStatus.Completed, CompletedUtc = now.AddDays(-1) }
        };

        var streak = VaultHealthService.CalculateOnTimeStreak(history, reminderIntervalDays: 7, now);

        Assert.Equal(3, streak);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
