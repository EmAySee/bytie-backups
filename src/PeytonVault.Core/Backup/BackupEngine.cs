using System.Diagnostics;
using System.IO.Hashing;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;

namespace PeytonVault.Core.Backup;

/// <summary>
/// Performs verified one-way synchronization from source to destination with _Archive versioning and XxHash64 verification.
/// </summary>
public sealed class BackupEngine
{
    public const string ArchiveRootFolderName = "_Archive";
    public const string MetadataRootFolderName = "_PeytonVault";
    public const string InstallerRootFolderName = "Install PeytonVault";
    private const string TempExtension = ".peytonvault_tmp";
    private const int CopyBufferSize = 128 * 1024;

    private static readonly HashSet<string> IgnoredItemNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "$RECYCLE.BIN",
        "System Volume Information",
        "Thumbs.db",
        ".DS_Store",
        ".Spotlight-V100",
        ".Trashes",
        ".fseventsd",
        ".TemporaryItems",
        ".VolumeIcon.icns",
        ".VolumeIcon.ico",
        ".apdisk",
        "Autorun.inf"
    };

    private readonly VaultConfigService _configService;
    private readonly BackupHistoryService _historyService;
    private readonly TimeProvider _timeProvider;

    public BackupEngine(
        VaultConfigService configService,
        BackupHistoryService historyService,
        TimeProvider? timeProvider = null)
    {
        _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public static bool IsIgnoredName(string name) =>
        IgnoredItemNames.Contains(name)
        || name.StartsWith("._", StringComparison.Ordinal);

    public async Task<BackupRunSummary> RunBackupAsync(
        VaultConfig config,
        IDriveProvider driveProvider,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(driveProvider);

        var startedUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var runStopwatch = Stopwatch.StartNew();

        var summary = new BackupRunSummary
        {
            StartedUtc = startedUtc,
            MachineName = Environment.MachineName,
            Platform = GetPlatformLabel()
        };

        if (!driveProvider.IsSourceConnected || !driveProvider.IsDestinationConnected)
        {
            return FinalizeFailure(summary, runStopwatch, "Source or destination drive is disconnected.");
        }

        var sourceRoot = driveProvider.SourceRootPath;
        var destinationRoot = driveProvider.DestinationRootPath;

        if (string.IsNullOrWhiteSpace(sourceRoot) || string.IsNullOrWhiteSpace(destinationRoot))
        {
            return FinalizeFailure(summary, runStopwatch, "Source or destination path is not configured.");
        }

        var fullSourceRoot = Path.GetFullPath(sourceRoot);
        var fullDestRoot = Path.GetFullPath(destinationRoot);

        if (string.Equals(fullSourceRoot.TrimEnd(Path.DirectorySeparatorChar), fullDestRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            return FinalizeFailure(summary, runStopwatch, "Source and destination paths cannot be identical.");
        }

        var dateFolder = _timeProvider.GetLocalNow().ToString("yyyy-MM-dd");
        var archiveDateRoot = Path.Combine(fullDestRoot, ArchiveRootFolderName, dateFolder);

        var filesCopied = 0;
        var filesSkipped = 0;
        var filesArchived = 0;
        var verifiedCount = 0;
        long bytesTransferred = 0;
        var totalProtectedFiles = 0;

        try
        {
            progress?.Report(new BackupProgress
            {
                Stage = "Scanning drives...",
                CurrentFile = string.Empty
            });

            var sourceFiles = await Task.Run(
                () => EnumerateNonIgnoredFiles(fullSourceRoot, skipArchiveRoot: false, cancellationToken),
                cancellationToken);

            var destFiles = await Task.Run(
                () => EnumerateNonIgnoredFiles(fullDestRoot, skipArchiveRoot: true, cancellationToken),
                cancellationToken);

            totalProtectedFiles = sourceFiles.Count;
            var totalProtectedBytes = sourceFiles.Values.Sum(f => f.Length);
            var previousProtectedBytes = config.LastBackupUtc.HasValue && config.TotalProtectedBytes > 0
                ? config.TotalProtectedBytes
                : destFiles.Values.Sum(f => f.Length);
            var protectedBytesDelta = totalProtectedBytes - previousProtectedBytes;

            var filesToCopy = new List<ScannedFile>();
            foreach (var srcFile in sourceFiles.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!destFiles.TryGetValue(srcFile.RelativePath, out var destFile))
                {
                    filesToCopy.Add(srcFile);
                    continue;
                }

                if (await NeedsUpdateAsync(srcFile, destFile, cancellationToken))
                {
                    filesToCopy.Add(srcFile);
                }
                else
                {
                    filesSkipped++;
                }
            }

            var filesToArchiveForDeletion = destFiles.Values
                .Where(df => !sourceFiles.ContainsKey(df.RelativePath))
                .ToList();

            var totalWorkFiles = filesToCopy.Count + filesToArchiveForDeletion.Count;
            var totalBytesToCopy = filesToCopy.Sum(f => f.Length);
            var filesCompleted = 0;
            var transferStopwatch = Stopwatch.StartNew();

            // 1. Archive files removed from source
            foreach (var removedFile in filesToArchiveForDeletion)
            {
                cancellationToken.ThrowIfCancellationRequested();

                progress?.Report(new BackupProgress
                {
                    Stage = "Archiving removed files...",
                    CurrentFile = removedFile.RelativePath,
                    FilesCompleted = filesCompleted,
                    TotalFiles = totalWorkFiles,
                    BytesPerSecond = 0,
                    EstimatedRemaining = null,
                    VerifiedCount = verifiedCount,
                    BytesProcessed = bytesTransferred,
                    TotalBytes = totalBytesToCopy
                });

                ArchiveExistingFile(removedFile.FullPath, archiveDateRoot, removedFile.RelativePath);
                filesArchived++;
                filesCompleted++;
            }

            if (filesToArchiveForDeletion.Count > 0)
            {
                PruneEmptyDirectories(fullDestRoot);
            }

            // 2. Copy new/modified files, archive overwritten copies, and verify with XxHash64
            foreach (var srcFile in filesToCopy)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var destFilePath = Path.Combine(fullDestRoot, srcFile.RelativePath);
                var destDirectory = Path.GetDirectoryName(destFilePath)!;
                Directory.CreateDirectory(destDirectory);

                var tempDestPath = destFilePath + TempExtension;

                try
                {
                    await CopyFileWithProgressAsync(
                        srcFile.FullPath,
                        tempDestPath,
                        srcFile.RelativePath,
                        filesCompleted,
                        totalWorkFiles,
                        verifiedCount,
                        totalBytesToCopy,
                        bytesTransferred,
                        transferStopwatch,
                        progress,
                        cancellationToken,
                        chunkSize => bytesTransferred += chunkSize);

                    // Verify copied temp file against source stream using XxHash64
                    progress?.Report(new BackupProgress
                    {
                        Stage = "Verifying checksums (XxHash64)...",
                        CurrentFile = srcFile.RelativePath,
                        FilesCompleted = filesCompleted,
                        TotalFiles = totalWorkFiles,
                        BytesPerSecond = ComputeRate(bytesTransferred, transferStopwatch.Elapsed),
                        EstimatedRemaining = ComputeEta(bytesTransferred, totalBytesToCopy, transferStopwatch.Elapsed),
                        VerifiedCount = verifiedCount,
                        BytesProcessed = bytesTransferred,
                        TotalBytes = totalBytesToCopy
                    });

                    var sourceHash = await ComputeXxHash64Async(srcFile.FullPath, cancellationToken);
                    var destHash = await ComputeXxHash64Async(tempDestPath, cancellationToken);

                    if (sourceHash != destHash)
                    {
                        throw new IOException(
                            $"XxHash64 verification mismatch for '{srcFile.RelativePath}' (source={sourceHash:X16}, dest={destHash:X16}).");
                    }

                    // Archive existing destination file only after new copy is verified
                    if (File.Exists(destFilePath))
                    {
                        ArchiveExistingFile(destFilePath, archiveDateRoot, srcFile.RelativePath);
                        filesArchived++;
                    }

                    File.Move(tempDestPath, destFilePath, overwrite: true);
                    File.SetLastWriteTimeUtc(destFilePath, srcFile.LastWriteTimeUtc);

                    filesCopied++;
                    verifiedCount++;
                    filesCompleted++;
                }
                catch
                {
                    TryDeleteFile(tempDestPath);
                    throw;
                }
            }

            var completedUtc = _timeProvider.GetUtcNow().UtcDateTime;
            runStopwatch.Stop();

            progress?.Report(new BackupProgress
            {
                Stage = "Backup verified",
                CurrentFile = string.Empty,
                FilesCompleted = totalWorkFiles,
                TotalFiles = totalWorkFiles,
                BytesPerSecond = ComputeRate(bytesTransferred, transferStopwatch.Elapsed),
                EstimatedRemaining = TimeSpan.Zero,
                VerifiedCount = verifiedCount,
                BytesProcessed = totalBytesToCopy,
                TotalBytes = totalBytesToCopy
            });

            summary.CompletedUtc = completedUtc;
            summary.Status = BackupRunStatus.Completed;
            summary.FilesCopied = filesCopied;
            summary.FilesSkippedUnchanged = filesSkipped;
            summary.FilesArchived = filesArchived;
            summary.VerifiedCount = verifiedCount;
            summary.TotalProtectedFiles = totalProtectedFiles;
            summary.TotalProtectedBytes = totalProtectedBytes;
            summary.ProtectedBytesDelta = protectedBytesDelta;
            summary.BytesTransferred = bytesTransferred;
            summary.DurationSeconds = runStopwatch.Elapsed.TotalSeconds;
            summary.ArchiveSubfolder = filesArchived > 0
                ? Path.Combine(ArchiveRootFolderName, dateFolder)
                : null;

            config.LastBackupUtc = completedUtc;
            config.TotalProtectedFiles = totalProtectedFiles;
            config.TotalProtectedBytes = totalProtectedBytes;
            if (config.SnoozedUntilUtc.HasValue && config.SnoozedUntilUtc.Value > completedUtc)
            {
                config.SnoozedUntilUtc = null;
            }

            _configService.Save(config);
            _historyService.Append(summary, fullDestRoot);

            return summary;
        }
        catch (OperationCanceledException)
        {
            runStopwatch.Stop();
            summary.CompletedUtc = _timeProvider.GetUtcNow().UtcDateTime;
            summary.Status = BackupRunStatus.Cancelled;
            summary.FilesCopied = filesCopied;
            summary.FilesSkippedUnchanged = filesSkipped;
            summary.FilesArchived = filesArchived;
            summary.VerifiedCount = verifiedCount;
            summary.TotalProtectedFiles = config.TotalProtectedFiles;
            summary.BytesTransferred = bytesTransferred;
            summary.DurationSeconds = runStopwatch.Elapsed.TotalSeconds;
            summary.ArchiveSubfolder = filesArchived > 0 ? Path.Combine(ArchiveRootFolderName, dateFolder) : null;
            summary.ErrorMessage = "Backup was cancelled.";

            _historyService.Append(summary, fullDestRoot);
            return summary;
        }
        catch (Exception ex)
        {
            runStopwatch.Stop();
            summary.CompletedUtc = _timeProvider.GetUtcNow().UtcDateTime;
            summary.Status = BackupRunStatus.Failed;
            summary.FilesCopied = filesCopied;
            summary.FilesSkippedUnchanged = filesSkipped;
            summary.FilesArchived = filesArchived;
            summary.VerifiedCount = verifiedCount;
            summary.TotalProtectedFiles = config.TotalProtectedFiles;
            summary.BytesTransferred = bytesTransferred;
            summary.DurationSeconds = runStopwatch.Elapsed.TotalSeconds;
            summary.ArchiveSubfolder = filesArchived > 0 ? Path.Combine(ArchiveRootFolderName, dateFolder) : null;
            summary.ErrorMessage = ex.Message;

            _historyService.Append(summary, fullDestRoot);
            return summary;
        }
    }

    private BackupRunSummary FinalizeFailure(BackupRunSummary summary, Stopwatch stopwatch, string errorMessage)
    {
        stopwatch.Stop();
        summary.CompletedUtc = _timeProvider.GetUtcNow().UtcDateTime;
        summary.Status = BackupRunStatus.Failed;
        summary.DurationSeconds = stopwatch.Elapsed.TotalSeconds;
        summary.ErrorMessage = errorMessage;
        _historyService.Append(summary);
        return summary;
    }

    private static string GetPlatformLabel()
    {
        if (OperatingSystem.IsMacOS()) return "macOS";
        if (OperatingSystem.IsWindows()) return "Windows";
        if (OperatingSystem.IsLinux()) return "Linux";
        return Environment.OSVersion.Platform.ToString();
    }

    private static Dictionary<string, ScannedFile> EnumerateNonIgnoredFiles(
        string rootPath,
        bool skipArchiveRoot,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, ScannedFile>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(rootPath))
        {
            return result;
        }

        var pendingDirs = new Stack<string>();
        pendingDirs.Push(rootPath);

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
                var dirName = Path.GetFileName(subDir);
                if (IsIgnoredName(dirName))
                {
                    continue;
                }

                if (skipArchiveRoot
                    && string.Equals(currentDir, rootPath, StringComparison.OrdinalIgnoreCase)
                    && (string.Equals(dirName, ArchiveRootFolderName, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(dirName, MetadataRootFolderName, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(dirName, InstallerRootFolderName, StringComparison.OrdinalIgnoreCase)))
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
                var fileName = Path.GetFileName(filePath);
                if (IsIgnoredName(fileName) || fileName.EndsWith(TempExtension, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var info = new FileInfo(filePath);
                var relativePath = Path.GetRelativePath(rootPath, filePath);
                result[relativePath] = new ScannedFile(
                    relativePath,
                    filePath,
                    info.Length,
                    info.LastWriteTimeUtc);
            }
        }

        return result;
    }

    private static async Task<bool> NeedsUpdateAsync(
        ScannedFile source,
        ScannedFile destination,
        CancellationToken cancellationToken)
    {
        if (source.Length != destination.Length)
        {
            return true;
        }

        if (source.LastWriteTimeUtc == destination.LastWriteTimeUtc)
        {
            return false;
        }

        // Timestamps differ: compare XxHash64 to handle FAT32/exFAT timestamp rounding without false overwrites
        // while still catching same-length edits.
        var sourceHash = await ComputeXxHash64Async(source.FullPath, cancellationToken);
        var destHash = await ComputeXxHash64Async(destination.FullPath, cancellationToken);
        return sourceHash != destHash;
    }

    private async Task CopyFileWithProgressAsync(
        string sourcePath,
        string tempDestPath,
        string relativePath,
        int filesCompleted,
        int totalFiles,
        int verifiedCount,
        long totalBytesToCopy,
        long bytesBeforeFile,
        Stopwatch transferStopwatch,
        IProgress<BackupProgress>? progress,
        CancellationToken cancellationToken,
        Action<int> onBytesWritten)
    {
        var buffer = new byte[CopyBufferSize];
        long fileBytesWritten = 0;
        var lastReportTicks = 0L;

        await using var sourceStream = new FileStream(
            sourcePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            CopyBufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        await using var destStream = new FileStream(
            tempDestPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            CopyBufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        progress?.Report(new BackupProgress
        {
            Stage = "Syncing files...",
            CurrentFile = relativePath,
            FilesCompleted = filesCompleted,
            TotalFiles = totalFiles,
            BytesPerSecond = ComputeRate(bytesBeforeFile, transferStopwatch.Elapsed),
            EstimatedRemaining = ComputeEta(bytesBeforeFile, totalBytesToCopy, transferStopwatch.Elapsed),
            VerifiedCount = verifiedCount,
            BytesProcessed = bytesBeforeFile,
            TotalBytes = totalBytesToCopy
        });

        int bytesRead;
        while ((bytesRead = await sourceStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            await destStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            fileBytesWritten += bytesRead;
            onBytesWritten(bytesRead);

            var nowTicks = transferStopwatch.ElapsedTicks;
            if (progress is not null && (nowTicks - lastReportTicks) >= TimeSpan.FromMilliseconds(50).Ticks)
            {
                lastReportTicks = nowTicks;
                var totalProcessed = bytesBeforeFile + fileBytesWritten;
                progress.Report(new BackupProgress
                {
                    Stage = "Syncing files...",
                    CurrentFile = relativePath,
                    FilesCompleted = filesCompleted,
                    TotalFiles = totalFiles,
                    BytesPerSecond = ComputeRate(totalProcessed, transferStopwatch.Elapsed),
                    EstimatedRemaining = ComputeEta(totalProcessed, totalBytesToCopy, transferStopwatch.Elapsed),
                    VerifiedCount = verifiedCount,
                    BytesProcessed = totalProcessed,
                    TotalBytes = totalBytesToCopy
                });
            }
        }

        await destStream.FlushAsync(cancellationToken);
    }

    public static async Task<ulong> ComputeXxHash64Async(string filePath, CancellationToken cancellationToken = default)
    {
        var hasher = new XxHash64();
        var buffer = new byte[CopyBufferSize];

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            CopyBufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        int bytesRead;
        while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            hasher.Append(buffer.AsSpan(0, bytesRead));
        }

        return hasher.GetCurrentHashAsUInt64();
    }

    private void ArchiveExistingFile(string existingDestPath, string archiveDateRoot, string relativePath)
    {
        var targetArchivePath = Path.Combine(archiveDateRoot, relativePath);
        var targetArchiveDir = Path.GetDirectoryName(targetArchivePath)!;
        Directory.CreateDirectory(targetArchiveDir);

        if (File.Exists(targetArchivePath))
        {
            var stamp = _timeProvider.GetLocalNow().ToString("HHmmssfff");
            var baseName = Path.GetFileNameWithoutExtension(targetArchivePath);
            var ext = Path.GetExtension(targetArchivePath);
            targetArchivePath = Path.Combine(targetArchiveDir, $"{baseName}_{stamp}{ext}");

            var counter = 2;
            while (File.Exists(targetArchivePath))
            {
                targetArchivePath = Path.Combine(targetArchiveDir, $"{baseName}_{stamp}_{counter++}{ext}");
            }
        }

        // Clear ReadOnly attribute if set so move succeeds cleanly
        var attrs = File.GetAttributes(existingDestPath);
        if ((attrs & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(existingDestPath, attrs & ~FileAttributes.ReadOnly);
        }

        File.Move(existingDestPath, targetArchivePath);
    }

    private static void PruneEmptyDirectories(string destinationRoot)
    {
        foreach (var dir in Directory.EnumerateDirectories(destinationRoot))
        {
            var name = Path.GetFileName(dir);
            if (IsIgnoredName(name)
                || string.Equals(name, ArchiveRootFolderName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, MetadataRootFolderName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            PruneRecursive(dir);
        }
    }

    private static void PruneRecursive(string directory)
    {
        foreach (var subDir in Directory.EnumerateDirectories(directory))
        {
            PruneRecursive(subDir);
        }

        if (!Directory.EnumerateFileSystemEntries(directory).Any())
        {
            try
            {
                Directory.Delete(directory, recursive: false);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static double ComputeRate(long bytesTransferred, TimeSpan elapsed)
    {
        var seconds = elapsed.TotalSeconds;
        return seconds >= 0.05 ? bytesTransferred / seconds : 0.0;
    }

    private static TimeSpan? ComputeEta(long bytesProcessed, long totalBytes, TimeSpan elapsed)
    {
        if (totalBytes <= 0 || bytesProcessed <= 0 || elapsed.TotalSeconds < 0.1)
        {
            return null;
        }

        var remaining = Math.Max(0, totalBytes - bytesProcessed);
        if (remaining == 0)
        {
            return TimeSpan.Zero;
        }

        var rate = bytesProcessed / elapsed.TotalSeconds;
        return rate > 1.0 ? TimeSpan.FromSeconds(remaining / rate) : null;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed record ScannedFile(
        string RelativePath,
        string FullPath,
        long Length,
        DateTime LastWriteTimeUtc);
}
