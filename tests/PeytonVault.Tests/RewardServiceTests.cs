using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Health;

namespace PeytonVault.Tests;

public sealed class RewardServiceTests
{
    [Fact]
    public void Evaluate_TracksWeeklyStreaksLongestStreakBadgesAndDataHistory()
    {
        var config = new VaultConfig
        {
            ReminderIntervalDays = 7,
            TotalProtectedFiles = 55
        };

        // 4 consecutive weeks ending on 2026-12-12, plus an older 5-week streak earlier in the year
        var nowUtc = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        var history = new List<BackupRunSummary>
        {
            // Older 5-week streak (best = 5)
            CompletedRun(new DateTime(2026, 8, 3, 12, 0, 0, DateTimeKind.Utc), 1000, 1000),
            CompletedRun(new DateTime(2026, 8, 10, 12, 0, 0, DateTimeKind.Utc), 1500, 500),
            CompletedRun(new DateTime(2026, 8, 17, 12, 0, 0, DateTimeKind.Utc), 2000, 500),
            CompletedRun(new DateTime(2026, 8, 24, 12, 0, 0, DateTimeKind.Utc), 2200, 200),
            CompletedRun(new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc), 2500, 300),

            // Current 3-week streak
            CompletedRun(new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc), 3000, 500),
            CompletedRun(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc), 3400, 400),
            CompletedRun(new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc), 4200, 800)
        };

        var snapshot = RewardService.Evaluate(config, history, nowUtc);

        Assert.Equal(3, snapshot.CurrentWeeklyStreak);
        Assert.Equal(5, snapshot.LongestWeeklyStreak);
        Assert.Equal(8, snapshot.TotalCompletedBackups);
        Assert.Equal(5, config.LongestWeeklyStreak);

        Assert.Contains(snapshot.Badges, b => b.Id == "FirstSpark" && b.IsUnlocked);
        Assert.Contains(snapshot.Badges, b => b.Id == "TwoWeeks" && b.IsUnlocked);
        Assert.Contains(snapshot.Badges, b => b.Id == "FourWeeks" && b.IsUnlocked);
        Assert.Contains(snapshot.Badges, b => b.Id == "FiftyFiles" && b.IsUnlocked);
        Assert.Contains(snapshot.Badges, b => b.Id == "EightWeeks" && !b.IsUnlocked);

        Assert.Equal(8, snapshot.DataHistory.Count);
        Assert.Equal(4200, snapshot.DataHistory[^1].TotalProtectedBytes);
        Assert.Equal(800, snapshot.DataHistory[^1].ProtectedBytesDelta);
    }

    private static BackupRunSummary CompletedRun(DateTime completedUtc, long totalBytes, long deltaBytes) =>
        new()
        {
            Status = BackupRunStatus.Completed,
            StartedUtc = completedUtc.AddSeconds(-5),
            CompletedUtc = completedUtc,
            TotalProtectedBytes = totalBytes,
            ProtectedBytesDelta = deltaBytes,
            TotalProtectedFiles = 10
        };
}
