using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;

namespace PeytonVault.Core.Health;

public enum VaultHealthState
{
    Healthy,
    DueSoon,
    Overdue,
    Syncing,
    Disconnected
}

public static class VaultHealthService
{
    public static VaultHealthState EvaluateHealth(
        VaultConfig config,
        IDriveProvider driveProvider,
        bool isSyncing,
        DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(driveProvider);

        if (isSyncing)
        {
            return VaultHealthState.Syncing;
        }

        if (!driveProvider.IsSourceConnected || !driveProvider.IsDestinationConnected)
        {
            return VaultHealthState.Disconnected;
        }

        var now = utcNow ?? DateTime.UtcNow;

        if (config.SnoozedUntilUtc.HasValue && config.SnoozedUntilUtc.Value > now)
        {
            return VaultHealthState.Healthy;
        }

        if (!config.LastBackupUtc.HasValue)
        {
            return VaultHealthState.Overdue;
        }

        var intervalDays = Math.Max(1, config.ReminderIntervalDays);
        var elapsedDays = (now - config.LastBackupUtc.Value).TotalDays;

        if (elapsedDays >= intervalDays)
        {
            return VaultHealthState.Overdue;
        }

        var dueSoonThreshold = Math.Max(0.5, intervalDays - 1.0);
        if (elapsedDays >= dueSoonThreshold)
        {
            return VaultHealthState.DueSoon;
        }

        return VaultHealthState.Healthy;
    }

    /// <summary>
    /// Counts consecutive successful backup runs that occurred within ReminderIntervalDays of each other
    /// and are still current as of <paramref name="utcNow"/>.
    /// </summary>
    public static int CalculateOnTimeStreak(
        IReadOnlyList<BackupRunSummary> history,
        int reminderIntervalDays,
        DateTime? utcNow = null)
    {
        if (history is null || history.Count == 0)
        {
            return 0;
        }

        var interval = TimeSpan.FromDays(Math.Max(1, reminderIntervalDays));
        var now = utcNow ?? DateTime.UtcNow;

        var completedRuns = history
            .Where(h => h.Status == BackupRunStatus.Completed)
            .OrderByDescending(h => h.CompletedUtc)
            .ToList();

        if (completedRuns.Count == 0)
        {
            return 0;
        }

        if ((now - completedRuns[0].CompletedUtc) > interval)
        {
            return 0;
        }

        var streak = 1;
        for (var i = 1; i < completedRuns.Count; i++)
        {
            var gap = completedRuns[i - 1].CompletedUtc - completedRuns[i].CompletedUtc;
            if (gap <= interval)
            {
                streak++;
            }
            else
            {
                break;
            }
        }

        return streak;
    }
}
