namespace PeytonVault.Core.History;

public sealed class FileVersionEntry
{
    public required string FullPath { get; init; }

    public required string FileName { get; init; }

    public required bool IsArchived { get; init; }

    public DateOnly? ArchiveDate { get; init; }

    public DateTime LastModifiedUtc { get; init; }

    public long SizeBytes { get; init; }

    public string KindLabel => IsArchived && ArchiveDate.HasValue
        ? $"Archived {ArchiveDate.Value:yyyy-MM-dd}"
        : "Current Copy";
}

public sealed class FileHistoryNode
{
    public required string Name { get; init; }

    public required string RelativePath { get; init; }

    public required bool IsDirectory { get; init; }

    public FileVersionEntry? LiveVersion { get; init; }

    public IReadOnlyList<FileVersionEntry> ArchivedVersions { get; init; } = [];

    public IReadOnlyList<FileHistoryNode> Children { get; init; } = [];

    public int ChangeCount => IsDirectory
        ? Children.Sum(c => c.ChangeCount)
        : ArchivedVersions.Count;

    public int TotalFilesCount => IsDirectory
        ? Children.Sum(c => c.TotalFilesCount)
        : 1;

    public bool IsDeletedFromVault => !IsDirectory && LiveVersion is null && ArchivedVersions.Count > 0;

    public IReadOnlyList<DateOnly> DistinctArchiveDates => IsDirectory
        ? Children
            .SelectMany(c => c.DistinctArchiveDates)
            .Distinct()
            .OrderByDescending(d => d)
            .ToList()
        : ArchivedVersions
            .Where(v => v.ArchiveDate.HasValue)
            .Select(v => v.ArchiveDate!.Value)
            .Distinct()
            .OrderByDescending(d => d)
            .ToList();

    public int DistinctArchiveDaysCount => DistinctArchiveDates.Count;

    public IReadOnlyList<FileVersionEntry> AllVersionsNewestFirst
    {
        get
        {
            if (IsDirectory)
            {
                return [];
            }

            var list = new List<FileVersionEntry>(ArchivedVersions.Count + 1);
            if (LiveVersion is not null)
            {
                list.Add(LiveVersion);
            }

            list.AddRange(ArchivedVersions);
            return list;
        }
    }
}

public sealed class VaultFileHistoryReport
{
    public IReadOnlyList<FileHistoryNode> RootNodes { get; init; } = [];

    public int TotalTrackedFiles { get; init; }

    public int FilesWithChanges { get; init; }

    public int TotalArchivedVersions { get; init; }

    public int ActiveArchiveDaysCount { get; init; }

    public string? ArchiveRootPath { get; init; }
}

public sealed record RestoreArchiveResult(
    string RestoredFileName,
    string TargetRelativePath,
    string PrimaryRestoredFullPath,
    IReadOnlyList<string> WrittenFullPaths);
