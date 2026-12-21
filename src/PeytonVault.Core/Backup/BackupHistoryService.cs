using System.Text.Json;
using System.Text.Json.Serialization;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Health;

namespace PeytonVault.Core.Backup;

/// <summary>
/// Persists and merges backup run summaries across both the local app-data cache
/// and the portable _PeytonVault\backup_history.json log on the destination backup drive.
/// </summary>
public sealed class BackupHistoryService
{
    public const string SharedHistoryFileName = "backup_history.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Lock _syncLock = new();
    private readonly string _localHistoryFilePath;

    public BackupHistoryService(string localHistoryFilePath)
    {
        if (string.IsNullOrWhiteSpace(localHistoryFilePath))
        {
            throw new ArgumentException("History file path must not be empty.", nameof(localHistoryFilePath));
        }

        _localHistoryFilePath = localHistoryFilePath;
    }

    public static string? GetSharedHistoryFilePath(string? destinationRootPath)
    {
        if (string.IsNullOrWhiteSpace(destinationRootPath) || !Directory.Exists(destinationRootPath))
        {
            return null;
        }

        return Path.Combine(
            Path.GetFullPath(destinationRootPath),
            BackupEngine.MetadataRootFolderName,
            SharedHistoryFileName);
    }

    /// <summary>
    /// Loads backup history, union-merging with the destination drive's _PeytonVault\backup_history.json
    /// whenever the destination drive is connected.
    /// </summary>
    public IReadOnlyList<BackupRunSummary> LoadHistory(string? destinationRootPath = null)
    {
        lock (_syncLock)
        {
            var localItems = LoadFromFile(_localHistoryFilePath);
            var sharedPath = GetSharedHistoryFilePath(destinationRootPath);

            if (sharedPath is null)
            {
                return localItems;
            }

            var sharedItems = LoadFromFile(sharedPath);
            var merged = MergeEntries(localItems, sharedItems);

            if (merged.Count != localItems.Count)
            {
                SaveToFile(_localHistoryFilePath, merged);
            }

            if (merged.Count != sharedItems.Count)
            {
                SaveToFile(sharedPath, merged);
            }

            return merged;
        }
    }

    /// <summary>
    /// Appends a backup summary and writes the merged log to both local storage and the destination drive.
    /// </summary>
    public void Append(BackupRunSummary summary, string? destinationRootPath = null)
    {
        ArgumentNullException.ThrowIfNull(summary);

        lock (_syncLock)
        {
            var localItems = LoadFromFile(_localHistoryFilePath);
            var sharedPath = GetSharedHistoryFilePath(destinationRootPath);
            var sharedItems = sharedPath is not null ? LoadFromFile(sharedPath) : [];

            var merged = MergeEntries(localItems, sharedItems);
            if (!merged.Any(m => m.RunId == summary.RunId))
            {
                merged.Add(summary);
            }

            merged = merged
                .OrderBy(m => m.CompletedUtc)
                .ThenBy(m => m.StartedUtc)
                .ToList();

            SaveToFile(_localHistoryFilePath, merged);

            if (sharedPath is not null)
            {
                SaveToFile(sharedPath, merged);
            }
        }
    }

    /// <summary>
    /// Synchronizes local VaultConfig metadata (LastBackupUtc, TotalProtectedFiles, TotalProtectedBytes,
    /// streaks, and badges) from the merged drive history when plugging the drive into another computer.
    /// </summary>
    public IReadOnlyList<BackupRunSummary> SyncConfigWithDrive(
        VaultConfig config,
        VaultConfigService configService,
        string? destinationRootPath,
        DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(configService);

        var merged = LoadHistory(destinationRootPath);
        var latestCompleted = merged
            .Where(h => h.Status == BackupRunStatus.Completed)
            .OrderByDescending(h => h.CompletedUtc)
            .FirstOrDefault();

        var changed = false;
        if (latestCompleted is not null &&
            (!config.LastBackupUtc.HasValue || latestCompleted.CompletedUtc > config.LastBackupUtc.Value))
        {
            config.LastBackupUtc = latestCompleted.CompletedUtc;
            config.TotalProtectedFiles = latestCompleted.TotalProtectedFiles;
            config.TotalProtectedBytes = latestCompleted.TotalProtectedBytes;
            changed = true;
        }

        var prevBestWeekly = config.LongestWeeklyStreak;
        var prevBestRun = config.LongestRunStreak;
        var prevBadges = config.UnlockedBadges?.Count ?? 0;

        RewardService.Evaluate(config, merged, utcNow);

        if (changed
            || config.LongestWeeklyStreak != prevBestWeekly
            || config.LongestRunStreak != prevBestRun
            || (config.UnlockedBadges?.Count ?? 0) != prevBadges)
        {
            configService.Save(config);
        }

        return merged;
    }

    private static List<BackupRunSummary> MergeEntries(
        IReadOnlyList<BackupRunSummary> first,
        IReadOnlyList<BackupRunSummary> second)
    {
        var byId = new Dictionary<Guid, BackupRunSummary>();

        foreach (var item in first)
        {
            byId[item.RunId] = item;
        }

        foreach (var item in second)
        {
            byId.TryAdd(item.RunId, item);
        }

        return byId.Values
            .OrderBy(m => m.CompletedUtc)
            .ThenBy(m => m.StartedUtc)
            .ToList();
    }

    private static List<BackupRunSummary> LoadFromFile(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<List<BackupRunSummary>>(json, JsonOptions) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static void SaveToFile(string path, List<BackupRunSummary> items)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(items, JsonOptions);
            var tempPath = path + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Keep app resilient if a removable volume is abruptly disconnected during metadata sync.
        }
    }
}
