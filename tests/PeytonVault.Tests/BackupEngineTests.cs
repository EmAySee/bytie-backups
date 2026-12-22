using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;

namespace PeytonVault.Tests;

public sealed class BackupEngineTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "PeytonVaultBackupTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task RunBackupAsync_CopiesVerifiesIgnoresSystemFilesAndUpdatesConfigAndHistory()
    {
        var fixedTime = new FixedTimeProvider(new DateTimeOffset(2026, 12, 12, 10, 30, 0, TimeSpan.Zero));
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var driveProvider = new MockFolderDriveProvider(config);
        var historyService = new BackupHistoryService(configService.HistoryFilePath);
        var engine = new BackupEngine(configService, historyService, fixedTime);

        // Create source files including ignored system/temp items
        var docsDir = Path.Combine(config.MockSourcePath, "Docs");
        Directory.CreateDirectory(docsDir);
        File.WriteAllText(Path.Combine(docsDir, "report.txt"), "Quarterly report content");
        File.WriteAllText(Path.Combine(config.MockSourcePath, "photo.jpg"), "JPEG_DATA_123456");

        Directory.CreateDirectory(Path.Combine(config.MockSourcePath, "$RECYCLE.BIN"));
        File.WriteAllText(Path.Combine(config.MockSourcePath, "$RECYCLE.BIN", "deleted.bin"), "ignored");
        Directory.CreateDirectory(Path.Combine(config.MockSourcePath, "System Volume Information"));
        File.WriteAllText(Path.Combine(config.MockSourcePath, "System Volume Information", "WPSettings.dat"), "ignored");
        File.WriteAllText(Path.Combine(config.MockSourcePath, "Thumbs.db"), "ignored");
        File.WriteAllText(Path.Combine(config.MockSourcePath, ".DS_Store"), "ignored");

        var reports = new List<BackupProgress>();
        var progress = new SyncProgress<BackupProgress>(reports.Add);

        var summary = await engine.RunBackupAsync(config, driveProvider, progress);

        Assert.Equal(BackupRunStatus.Completed, summary.Status);
        Assert.Equal(2, summary.FilesCopied);
        Assert.Equal(2, summary.VerifiedCount);
        Assert.Equal(2, summary.TotalProtectedFiles);
        Assert.Equal(0, summary.FilesArchived);
        Assert.Equal(2, config.TotalProtectedFiles);
        Assert.Equal(fixedTime.GetUtcNow().UtcDateTime, config.LastBackupUtc);

        Assert.True(File.Exists(Path.Combine(config.MockDestinationPath, "Docs", "report.txt")));
        Assert.True(File.Exists(Path.Combine(config.MockDestinationPath, "photo.jpg")));
        Assert.False(Directory.Exists(Path.Combine(config.MockDestinationPath, "$RECYCLE.BIN")));
        Assert.False(Directory.Exists(Path.Combine(config.MockDestinationPath, "System Volume Information")));
        Assert.False(File.Exists(Path.Combine(config.MockDestinationPath, "Thumbs.db")));
        Assert.False(File.Exists(Path.Combine(config.MockDestinationPath, ".DS_Store")));

        Assert.Contains(reports, r => r.VerifiedCount == 2 && r.FilesCompleted == 2 && r.TotalFiles == 2);
        Assert.Single(historyService.LoadHistory());
    }

    [Fact]
    public async Task RunBackupAsync_ArchivesOverwrittenAndDeletedFilesIntoDatedArchiveFolder()
    {
        var day = new DateTimeOffset(2026, 12, 12, 14, 0, 0, TimeSpan.Zero);
        var fixedTime = new FixedTimeProvider(day);
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var driveProvider = new MockFolderDriveProvider(config);
        var historyService = new BackupHistoryService(configService.HistoryFilePath);
        var engine = new BackupEngine(configService, historyService, fixedTime);

        var fileA = Path.Combine(config.MockSourcePath, "notes.txt");
        var fileB = Path.Combine(config.MockSourcePath, "old", "legacy.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(fileB)!);
        File.WriteAllText(fileA, "version-1");
        File.WriteAllText(fileB, "legacy-content");

        var first = await engine.RunBackupAsync(config, driveProvider);
        Assert.Equal(2, first.VerifiedCount);

        // Overwrite notes.txt and remove old/legacy.txt from source
        File.WriteAllText(fileA, "version-2-updated");
        File.SetLastWriteTimeUtc(fileA, DateTime.UtcNow.AddSeconds(5));
        File.Delete(fileB);

        var second = await engine.RunBackupAsync(config, driveProvider);

        Assert.Equal(BackupRunStatus.Completed, second.Status);
        Assert.Equal(1, second.FilesCopied);
        Assert.Equal(1, second.VerifiedCount);
        Assert.Equal(2, second.FilesArchived);
        Assert.Equal(1, second.TotalProtectedFiles);

        var expectedDateFolder = fixedTime.GetLocalNow().ToString("yyyy-MM-dd");
        var archivedNotes = Path.Combine(config.MockDestinationPath, "_Archive", expectedDateFolder, "notes.txt");
        var archivedLegacy = Path.Combine(config.MockDestinationPath, "_Archive", expectedDateFolder, "old", "legacy.txt");

        Assert.True(File.Exists(archivedNotes));
        Assert.Equal("version-1", File.ReadAllText(archivedNotes));
        Assert.True(File.Exists(archivedLegacy));
        Assert.Equal("legacy-content", File.ReadAllText(archivedLegacy));
        Assert.Equal("version-2-updated", File.ReadAllText(Path.Combine(config.MockDestinationPath, "notes.txt")));
        Assert.False(File.Exists(Path.Combine(config.MockDestinationPath, "old", "legacy.txt")));

        // Subsequent run with no changes should skip unchanged files AND leave _Archive intact
        var third = await engine.RunBackupAsync(config, driveProvider);
        Assert.Equal(0, third.FilesCopied);
        Assert.Equal(0, third.FilesArchived);
        Assert.Equal(1, third.FilesSkippedUnchanged);
        Assert.True(File.Exists(archivedNotes));
        Assert.True(File.Exists(archivedLegacy));
    }

    [Fact]
    public async Task RunBackupAsync_WhenCancelled_RecordsCancelledAndCleansTempFiles()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var driveProvider = new MockFolderDriveProvider(config);
        var historyService = new BackupHistoryService(configService.HistoryFilePath);
        var engine = new BackupEngine(configService, historyService);

        File.WriteAllText(Path.Combine(config.MockSourcePath, "item.txt"), "hello world");

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var summary = await engine.RunBackupAsync(config, driveProvider, cancellationToken: cts.Token);

        Assert.Equal(BackupRunStatus.Cancelled, summary.Status);
        Assert.Null(config.LastBackupUtc);
        Assert.Empty(Directory.GetFiles(config.MockDestinationPath, "*.peytonvault_tmp", SearchOption.AllDirectories));
        Assert.Single(historyService.LoadHistory());
    }

    [Fact]
    public async Task RunBackupAsync_PreservesInstallPeytonVaultFolderOnDestination()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var driveProvider = new MockFolderDriveProvider(config);
        var historyService = new BackupHistoryService(configService.HistoryFilePath);
        var engine = new BackupEngine(configService, historyService);

        File.WriteAllText(Path.Combine(config.MockSourcePath, "photo.png"), "source-bytes");

        var installerDir = Path.Combine(config.MockDestinationPath, BackupEngine.InstallerRootFolderName, "Windows");
        Directory.CreateDirectory(installerDir);
        var installerFile = Path.Combine(installerDir, "Install PeytonVault.cmd");
        File.WriteAllText(installerFile, "@echo off");

        var summary = await engine.RunBackupAsync(config, driveProvider);

        Assert.Equal(BackupRunStatus.Completed, summary.Status);
        Assert.Equal(0, summary.FilesArchived);
        Assert.True(File.Exists(installerFile));

        var report = new PeytonVault.Core.History.FileHistoryService().BuildReport(config.MockDestinationPath);
        Assert.DoesNotContain(report.RootNodes, n => n.Name == BackupEngine.InstallerRootFolderName);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
