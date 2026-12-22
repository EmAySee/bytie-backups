using System.Globalization;
using System.Text.RegularExpressions;
using PeytonVault.Core.Backup;

namespace PeytonVault.Core.History;

/// <summary>
/// Scans the vault destination and _Archive\&lt;yyyy-MM-dd&gt;\ folders to build a hierarchical
/// file history tree showing how many times and on which days each file changed.
/// </summary>
public sealed partial class FileHistoryService
{
    [GeneratedRegex(@"^(.+?)_(\d{9})(?:_\d+)?$")]
    private static partial Regex SameDayArchiveSuffixRegex();

    public Task<VaultFileHistoryReport> BuildReportAsync(
        string? destinationRootPath,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => BuildReport(destinationRootPath, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Copies an archived snapshot back to the same relative folder with _archive_&lt;yyyy-MM-dd&gt; appended
    /// so it sorts alongside the original file and survives subsequent one-way syncs.
    /// </summary>
    public RestoreArchiveResult RestoreArchivedFileToFolder(
        string logicalRelativePath,
        FileVersionEntry archivedEntry,
        string? sourceRootPath,
        string? destinationRootPath)
    {
        var targets = ValidateRestoreTargets(archivedEntry, sourceRootPath, destinationRootPath);

        var dir = Path.GetDirectoryName(logicalRelativePath) ?? string.Empty;
        var canonicalName = Path.GetFileName(logicalRelativePath);
        var stem = Path.GetFileNameWithoutExtension(canonicalName);
        var ext = Path.GetExtension(canonicalName);
        var dateStamp = (archivedEntry.ArchiveDate ?? DateOnly.FromDateTime(archivedEntry.LastModifiedUtc.ToLocalTime()))
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var candidateFileName = $"{stem}_archive_{dateStamp}{ext}";
        var candidateRelativePath = string.IsNullOrEmpty(dir)
            ? candidateFileName
            : Path.Combine(dir, candidateFileName);

        var counter = 2;
        while (targets.Any(root => File.Exists(Path.Combine(root, candidateRelativePath))))
        {
            candidateFileName = $"{stem}_archive_{dateStamp}_{counter++}{ext}";
            candidateRelativePath = string.IsNullOrEmpty(dir)
                ? candidateFileName
                : Path.Combine(dir, candidateFileName);
        }

        return CopyArchivedFileToTargets(archivedEntry.FullPath, targets, candidateRelativePath, candidateFileName);
    }

    /// <summary>
    /// Restores an archived snapshot for a missing file back to its exact original filename and folder
    /// without adding an _archive date suffix. Fails safely if a live copy already exists.
    /// </summary>
    public RestoreArchiveResult RestoreOriginalFileToFolder(
        string logicalRelativePath,
        FileVersionEntry archivedEntry,
        string? sourceRootPath,
        string? destinationRootPath)
    {
        var targets = ValidateRestoreTargets(archivedEntry, sourceRootPath, destinationRootPath);
        var canonicalFileName = Path.GetFileName(logicalRelativePath);

        foreach (var root in targets)
        {
            var existingTarget = Path.Combine(root, logicalRelativePath);
            if (File.Exists(existingTarget))
            {
                throw new InvalidOperationException(
                    $"Original file \"{canonicalFileName}\" already exists at \"{existingTarget}\". Use Restore Copy instead.");
            }
        }

        return CopyArchivedFileToTargets(archivedEntry.FullPath, targets, logicalRelativePath, canonicalFileName);
    }

    private static List<string> ValidateRestoreTargets(
        FileVersionEntry archivedEntry,
        string? sourceRootPath,
        string? destinationRootPath)
    {
        ArgumentNullException.ThrowIfNull(archivedEntry);
        if (!File.Exists(archivedEntry.FullPath))
        {
            throw new FileNotFoundException("Archived snapshot file was not found.", archivedEntry.FullPath);
        }

        var targets = new List<string>();
        if (!string.IsNullOrWhiteSpace(sourceRootPath) && Directory.Exists(sourceRootPath))
        {
            targets.Add(Path.GetFullPath(sourceRootPath));
        }

        if (!string.IsNullOrWhiteSpace(destinationRootPath) && Directory.Exists(destinationRootPath))
        {
            var fullDest = Path.GetFullPath(destinationRootPath);
            if (!targets.Contains(fullDest, StringComparer.OrdinalIgnoreCase))
            {
                targets.Add(fullDest);
            }
        }

        if (targets.Count == 0)
        {
            throw new InvalidOperationException("Connect source or destination drive before restoring an archived file.");
        }

        return targets;
    }

    private static RestoreArchiveResult CopyArchivedFileToTargets(
        string archivedFullPath,
        IReadOnlyList<string> targets,
        string targetRelativePath,
        string restoredFileName)
    {
        var sourceLastWrite = File.GetLastWriteTimeUtc(archivedFullPath);
        var writtenPaths = new List<string>(targets.Count);

        foreach (var root in targets)
        {
            var targetFullPath = Path.Combine(root, targetRelativePath);
            var targetDir = Path.GetDirectoryName(targetFullPath)!;
            Directory.CreateDirectory(targetDir);
            File.Copy(archivedFullPath, targetFullPath, overwrite: false);
            File.SetLastWriteTimeUtc(targetFullPath, sourceLastWrite);
            writtenPaths.Add(targetFullPath);
        }

        return new RestoreArchiveResult(
            RestoredFileName: restoredFileName,
            TargetRelativePath: targetRelativePath,
            PrimaryRestoredFullPath: writtenPaths[0],
            WrittenFullPaths: writtenPaths);
    }

    public VaultFileHistoryReport BuildReport(
        string? destinationRootPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationRootPath) || !Directory.Exists(destinationRootPath))
        {
            return new VaultFileHistoryReport();
        }

        var fullDestRoot = Path.GetFullPath(destinationRootPath);
        var archiveRoot = Path.Combine(fullDestRoot, BackupEngine.ArchiveRootFolderName);

        var liveEntries = new Dictionary<string, FileVersionEntry>(StringComparer.OrdinalIgnoreCase);
        var archivedEntriesByPath = new Dictionary<string, List<FileVersionEntry>>(StringComparer.OrdinalIgnoreCase);
        var distinctDays = new HashSet<DateOnly>();

        // 1. Scan live destination files (skipping _Archive and ignored system/temp items)
        ScanLiveFiles(fullDestRoot, liveEntries, cancellationToken);

        // 2. Scan _Archive\<yyyy-MM-dd>\... snapshots
        if (Directory.Exists(archiveRoot))
        {
            foreach (var dateDir in Directory.EnumerateDirectories(archiveRoot))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var folderName = Path.GetFileName(dateDir);
                if (!DateOnly.TryParseExact(folderName, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var archiveDate))
                {
                    continue;
                }

                distinctDays.Add(archiveDate);
                ScanArchiveDateFolder(dateDir, archiveDate, liveEntries, archivedEntriesByPath, cancellationToken);
            }
        }

        // 3. Merge into a directory/file tree
        var allPaths = new HashSet<string>(liveEntries.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var path in archivedEntriesByPath.Keys)
        {
            allPaths.Add(path);
        }

        var rootBuilder = new DirectoryBuilder(string.Empty, string.Empty);

        foreach (var relativePath in allPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            liveEntries.TryGetValue(relativePath, out var live);
            archivedEntriesByPath.TryGetValue(relativePath, out var archivedList);

            var sortedArchived = archivedList is not null
                ? archivedList
                    .OrderByDescending(v => v.ArchiveDate)
                    .ThenByDescending(v => v.LastModifiedUtc)
                    .ToList()
                : [];

            var fileNode = new FileHistoryNode
            {
                Name = Path.GetFileName(relativePath),
                RelativePath = relativePath,
                IsDirectory = false,
                LiveVersion = live,
                ArchivedVersions = sortedArchived
            };

            rootBuilder.InsertFile(relativePath, fileNode);
        }

        var rootNodes = rootBuilder.BuildChildren();
        var totalArchivedVersions = archivedEntriesByPath.Values.Sum(v => v.Count);
        var filesWithChanges = allPaths.Count(p => archivedEntriesByPath.TryGetValue(p, out var list) && list.Count > 0);

        return new VaultFileHistoryReport
        {
            RootNodes = rootNodes,
            TotalTrackedFiles = allPaths.Count,
            FilesWithChanges = filesWithChanges,
            TotalArchivedVersions = totalArchivedVersions,
            ActiveArchiveDaysCount = distinctDays.Count,
            ArchiveRootPath = Directory.Exists(archiveRoot) ? archiveRoot : null
        };
    }

    private static void ScanLiveFiles(
        string destRoot,
        Dictionary<string, FileVersionEntry> liveEntries,
        CancellationToken cancellationToken)
    {
        var pendingDirs = new Stack<string>();
        pendingDirs.Push(destRoot);

        while (pendingDirs.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentDir = pendingDirs.Pop();

            IEnumerable<string> subDirs;
            try
            {
                subDirs = Directory.EnumerateDirectories(currentDir);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var subDir in subDirs)
            {
                var name = Path.GetFileName(subDir);
                if (BackupEngine.IsIgnoredName(name))
                {
                    continue;
                }

                if (string.Equals(currentDir, destRoot, StringComparison.OrdinalIgnoreCase)
                    && (string.Equals(name, BackupEngine.ArchiveRootFolderName, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(name, BackupEngine.MetadataRootFolderName, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(name, BackupEngine.InstallerRootFolderName, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                pendingDirs.Push(subDir);
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(currentDir);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var filePath in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(filePath);
                if (BackupEngine.IsIgnoredName(name) || name.EndsWith(".peytonvault_tmp", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var info = new FileInfo(filePath);
                var relativePath = Path.GetRelativePath(destRoot, filePath);

                liveEntries[relativePath] = new FileVersionEntry
                {
                    FullPath = filePath,
                    FileName = name,
                    IsArchived = false,
                    ArchiveDate = null,
                    LastModifiedUtc = info.LastWriteTimeUtc,
                    SizeBytes = info.Length
                };
            }
        }
    }

    private static void ScanArchiveDateFolder(
        string dateFolder,
        DateOnly archiveDate,
        Dictionary<string, FileVersionEntry> liveEntries,
        Dictionary<string, List<FileVersionEntry>> archivedEntriesByPath,
        CancellationToken cancellationToken)
    {
        var pendingDirs = new Stack<string>();
        pendingDirs.Push(dateFolder);

        while (pendingDirs.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentDir = pendingDirs.Pop();

            IEnumerable<string> subDirs;
            try
            {
                subDirs = Directory.EnumerateDirectories(currentDir);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var subDir in subDirs)
            {
                pendingDirs.Push(subDir);
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(currentDir);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var filePath in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var info = new FileInfo(filePath);
                if (BackupEngine.IsIgnoredName(info.Name))
                {
                    continue;
                }

                var rawRelativePath = Path.GetRelativePath(dateFolder, filePath);
                var logicalRelativePath = NormalizeArchivedRelativePath(rawRelativePath, liveEntries, archivedEntriesByPath);

                if (!archivedEntriesByPath.TryGetValue(logicalRelativePath, out var list))
                {
                    list = [];
                    archivedEntriesByPath[logicalRelativePath] = list;
                }

                list.Add(new FileVersionEntry
                {
                    FullPath = filePath,
                    FileName = info.Name,
                    IsArchived = true,
                    ArchiveDate = archiveDate,
                    LastModifiedUtc = info.LastWriteTimeUtc,
                    SizeBytes = info.Length
                });
            }
        }
    }

    private static string NormalizeArchivedRelativePath(
        string rawRelativePath,
        Dictionary<string, FileVersionEntry> liveEntries,
        Dictionary<string, List<FileVersionEntry>> archivedEntriesByPath)
    {
        var fileName = Path.GetFileName(rawRelativePath);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);

        var match = SameDayArchiveSuffixRegex().Match(stem);
        if (!match.Success)
        {
            return rawRelativePath;
        }

        var stamp = match.Groups[2].Value;
        if (!IsValidTimeStampPrefix(stamp))
        {
            return rawRelativePath;
        }

        var originalStem = match.Groups[1].Value;
        var dir = Path.GetDirectoryName(rawRelativePath);
        var candidate = string.IsNullOrEmpty(dir)
            ? originalStem + ext
            : Path.Combine(dir, originalStem + ext);

        // Group same-day suffixed snapshots with the canonical file path when it matches
        // a known live file, another archive entry, or carries a valid HHmmssfff archive stamp.
        if (liveEntries.ContainsKey(candidate) || archivedEntriesByPath.ContainsKey(candidate) || !liveEntries.ContainsKey(rawRelativePath))
        {
            return candidate;
        }

        return rawRelativePath;
    }

    private static bool IsValidTimeStampPrefix(string nineDigits)
    {
        if (nineDigits.Length != 9)
        {
            return false;
        }

        var hh = int.Parse(nineDigits.AsSpan(0, 2), CultureInfo.InvariantCulture);
        var mm = int.Parse(nineDigits.AsSpan(2, 2), CultureInfo.InvariantCulture);
        var ss = int.Parse(nineDigits.AsSpan(4, 2), CultureInfo.InvariantCulture);
        return hh is >= 0 and <= 23 && mm is >= 0 and <= 59 && ss is >= 0 and <= 59;
    }

    private sealed class DirectoryBuilder(string name, string relativePath)
    {
        private readonly Dictionary<string, DirectoryBuilder> _subDirs = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<FileHistoryNode> _files = [];

        public void InsertFile(string relativePath, FileHistoryNode fileNode)
        {
            var segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var current = this;

            for (var i = 0; i < segments.Length - 1; i++)
            {
                var seg = segments[i];
                if (!current._subDirs.TryGetValue(seg, out var child))
                {
                    var childRel = string.IsNullOrEmpty(current.RelativePath)
                        ? seg
                        : Path.Combine(current.RelativePath, seg);
                    child = new DirectoryBuilder(seg, childRel);
                    current._subDirs[seg] = child;
                }

                current = child;
            }

            current._files.Add(fileNode);
        }

        public string Name { get; } = name;

        public string RelativePath { get; } = relativePath;

        public IReadOnlyList<FileHistoryNode> BuildChildren()
        {
            var nodes = new List<FileHistoryNode>(_subDirs.Count + _files.Count);

            foreach (var dir in _subDirs.Values.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            {
                nodes.Add(new FileHistoryNode
                {
                    Name = dir.Name,
                    RelativePath = dir.RelativePath,
                    IsDirectory = true,
                    Children = dir.BuildChildren()
                });
            }

            nodes.AddRange(_files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase));
            return nodes;
        }
    }
}
