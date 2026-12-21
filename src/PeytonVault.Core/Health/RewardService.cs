using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;

namespace PeytonVault.Core.Health;

public sealed record VaultBadge(
    string Id,
    string Title,
    string Description,
    bool IsUnlocked);

public sealed record DataFootprintPoint(
    DateTime TimestampLocal,
    long TotalProtectedBytes,
    long ProtectedBytesDelta,
    int TotalProtectedFiles);

public sealed record VaultRewardSnapshot(
    int CurrentWeeklyStreak,
    int LongestWeeklyStreak,
    int CurrentRunStreak,
    int LongestRunStreak,
    int TotalCompletedBackups,
    int GraceShields,
    string RankTitle,
    IReadOnlyList<VaultBadge> Badges,
    IReadOnlyList<DataFootprintPoint> DataHistory);

/// <summary>
/// Computes ADHD-friendly streaks (weeks in a row, all-time bests), collectible badges,
/// and historical protected data volume changes.
/// </summary>
public static class RewardService
{
    public static VaultRewardSnapshot Evaluate(
        VaultConfig config,
        IReadOnlyList<BackupRunSummary> history,
        DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        history ??= [];

        var nowUtc = utcNow ?? DateTime.UtcNow;
        var completedRuns = history
            .Where(h => h.Status == BackupRunStatus.Completed)
            .OrderBy(h => h.CompletedUtc)
            .ToList();

        var totalCompleted = completedRuns.Count;
        var currentWeeklyStreak = CalculateConsecutiveWeeks(completedRuns, nowUtc);
        var historicalBestWeekly = CalculateBestConsecutiveWeeks(completedRuns);
        var longestWeekly = Math.Max(config.LongestWeeklyStreak, Math.Max(currentWeeklyStreak, historicalBestWeekly));

        var currentRunStreak = VaultHealthService.CalculateOnTimeStreak(completedRuns, config.ReminderIntervalDays, nowUtc);
        var longestRunStreak = Math.Max(config.LongestRunStreak, currentRunStreak);

        if (longestWeekly > config.LongestWeeklyStreak)
        {
            config.LongestWeeklyStreak = longestWeekly;
        }

        if (longestRunStreak > config.LongestRunStreak)
        {
            config.LongestRunStreak = longestRunStreak;
        }

        var unlocked = new HashSet<string>(config.UnlockedBadges ?? [], StringComparer.OrdinalIgnoreCase);

        if (totalCompleted >= 1) unlocked.Add("FirstSpark");
        if (longestWeekly >= 2) unlocked.Add("TwoWeeks");
        if (longestWeekly >= 4) unlocked.Add("FourWeeks");
        if (longestWeekly >= 8) unlocked.Add("EightWeeks");
        if (config.TotalProtectedFiles >= 50 || completedRuns.Any(r => r.TotalProtectedFiles >= 50)) unlocked.Add("FiftyFiles");

        config.UnlockedBadges = unlocked.ToList();

        var badges = new List<VaultBadge>
        {
            new("FirstSpark", "First Spark", "Complete your 1st verified backup", unlocked.Contains("FirstSpark")),
            new("TwoWeeks", "Double Down", "Back up 2 weeks in a row", unlocked.Contains("TwoWeeks")),
            new("FourWeeks", "Moon Cycle", "Back up 4 weeks in a row", unlocked.Contains("FourWeeks")),
            new("EightWeeks", "Prism Legend", "Back up 8 weeks in a row", unlocked.Contains("EightWeeks")),
            new("FiftyFiles", "Hoard Keeper", "Protect 50+ files in your vault", unlocked.Contains("FiftyFiles")),
            new("TimeTraveler", "Time Traveler", "Restore a snapshot copy from _Archive", unlocked.Contains("TimeTraveler"))
        };

        var unlockedCount = badges.Count(b => b.IsUnlocked);
        var rankTitle = unlockedCount switch
        {
            >= 6 => "Master Archivist",
            >= 4 => "Prism Guardian",
            >= 2 => "Vault Keeper",
            >= 1 => "Spark Starter",
            _ => "Vault Rookie"
        };

        var dataHistory = completedRuns
            .TakeLast(14)
            .Select(r => new DataFootprintPoint(
                r.CompletedUtc.ToLocalTime(),
                r.TotalProtectedBytes,
                r.ProtectedBytesDelta,
                r.TotalProtectedFiles))
            .ToList();

        return new VaultRewardSnapshot(
            CurrentWeeklyStreak: currentWeeklyStreak,
            LongestWeeklyStreak: longestWeekly,
            CurrentRunStreak: currentRunStreak,
            LongestRunStreak: longestRunStreak,
            TotalCompletedBackups: totalCompleted,
            GraceShields: Math.Max(0, config.GraceShields),
            RankTitle: rankTitle,
            Badges: badges,
            DataHistory: dataHistory);
    }

    public static void GrantBadge(VaultConfig config, string badgeId)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.UnlockedBadges ??= [];
        if (!config.UnlockedBadges.Contains(badgeId, StringComparer.OrdinalIgnoreCase))
        {
            config.UnlockedBadges.Add(badgeId);
        }
    }

    public static int CalculateConsecutiveWeeks(IReadOnlyList<BackupRunSummary> completedRuns, DateTime utcNow)
    {
        if (completedRuns.Count == 0)
        {
            return 0;
        }

        var weeksWithBackup = completedRuns
            .Select(r => GetWeekStartMonday(r.CompletedUtc.ToLocalTime().Date))
            .ToHashSet();

        var thisWeek = GetWeekStartMonday(utcNow.ToLocalTime().Date);
        var cursor = weeksWithBackup.Contains(thisWeek)
            ? thisWeek
            : thisWeek.AddDays(-7);

        if (!weeksWithBackup.Contains(cursor))
        {
            return 0;
        }

        var streak = 0;
        while (weeksWithBackup.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-7);
        }

        return streak;
    }

    public static int CalculateBestConsecutiveWeeks(IReadOnlyList<BackupRunSummary> completedRuns)
    {
        if (completedRuns.Count == 0)
        {
            return 0;
        }

        var orderedWeeks = completedRuns
            .Select(r => GetWeekStartMonday(r.CompletedUtc.ToLocalTime().Date))
            .Distinct()
            .OrderBy(w => w)
            .ToList();

        var best = 1;
        var current = 1;

        for (var i = 1; i < orderedWeeks.Count; i++)
        {
            if ((orderedWeeks[i] - orderedWeeks[i - 1]).Days == 7)
            {
                current++;
                if (current > best)
                {
                    best = current;
                }
            }
            else
            {
                current = 1;
            }
        }

        return best;
    }

    private static DateTime GetWeekStartMonday(DateTime date)
    {
        var diff = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-diff).Date;
    }
}
