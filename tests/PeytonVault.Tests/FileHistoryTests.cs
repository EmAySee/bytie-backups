using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;
using PeytonVault.Core.History;
using PeytonVault.ViewModels;

namespace PeytonVault.Tests;

public sealed class FileHistoryTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "PeytonVaultHistoryTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void BuildReport_GroupsTenArchivedEditsAcrossThreeDaysUnderFileTree()
    {
        var destRoot = Path.Combine(_tempRoot, "Dest");
        var docsLiveDir = Path.Combine(destRoot, "Docs");
        Directory.CreateDirectory(docsLiveDir);
        File.WriteAllText(Path.Combine(docsLiveDir, "journal.md"), "latest-v11");
        File.WriteAllText(Path.Combine(destRoot, "unchanged.txt"), "steady");

        // Day 1: 3 archived changes
        var day1 = Path.Combine(destRoot, "_Archive", "2026-12-10", "Docs");
        Directory.CreateDirectory(day1);
        File.WriteAllText(Path.Combine(day1, "journal.md"), "v1");
        File.WriteAllText(Path.Combine(day1, "journal_091500100.md"), "v2");
        File.WriteAllText(Path.Combine(day1, "journal_142010200.md"), "v3");

        // Day 2: 4 archived changes
        var day2 = Path.Combine(destRoot, "_Archive", "2026-12-11", "Docs");
        Directory.CreateDirectory(day2);
        File.WriteAllText(Path.Combine(day2, "journal.md"), "v4");
        File.WriteAllText(Path.Combine(day2, "journal_101010100.md"), "v5");
        File.WriteAllText(Path.Combine(day2, "journal_111010100.md"), "v6");
        File.WriteAllText(Path.Combine(day2, "journal_121010100.md"), "v7");

        // Day 3: 3 archived changes + 1 deleted-only file
        var day3 = Path.Combine(destRoot, "_Archive", "2026-12-12", "Docs");
        Directory.CreateDirectory(day3);
        File.WriteAllText(Path.Combine(day3, "journal.md"), "v8");
        File.WriteAllText(Path.Combine(day3, "journal_080000100.md"), "v9");
        File.WriteAllText(Path.Combine(day3, "journal_080000100_2.md"), "v10");
        File.WriteAllText(Path.Combine(destRoot, "_Archive", "2026-12-12", "removed.txt"), "old-removed");

        var service = new FileHistoryService();
        var report = service.BuildReport(destRoot);

        Assert.Equal(3, report.TotalTrackedFiles);
        Assert.Equal(2, report.FilesWithChanges);
        Assert.Equal(11, report.TotalArchivedVersions);
        Assert.Equal(3, report.ActiveArchiveDaysCount);

        var docsFolder = Assert.Single(report.RootNodes, n => n.IsDirectory && n.Name == "Docs");
        Assert.Equal(10, docsFolder.ChangeCount);

        var journalNode = Assert.Single(docsFolder.Children, n => !n.IsDirectory && n.Name == "journal.md");
        Assert.NotNull(journalNode.LiveVersion);
        Assert.Equal(10, journalNode.ChangeCount);
        Assert.Equal(3, journalNode.DistinctArchiveDaysCount);
        Assert.Equal(11, journalNode.AllVersionsNewestFirst.Count);

        var removedNode = Assert.Single(report.RootNodes, n => !n.IsDirectory && n.Name == "removed.txt");
        Assert.True(removedNode.IsDeletedFromVault);
        Assert.Equal(1, removedNode.ChangeCount);
    }

    [Fact]
    public async Task FileHistoryViewModel_FiltersTreeAndOpensClickedArchivedFile()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var provider = new MockFolderDriveProvider(config);

        var livePath = Path.Combine(config.MockDestinationPath, "notes.txt");
        File.WriteAllText(livePath, "current");
        File.WriteAllText(Path.Combine(config.MockDestinationPath, "static.txt"), "static");

        var archivedDir = Path.Combine(config.MockDestinationPath, "_Archive", "2026-12-12");
        Directory.CreateDirectory(archivedDir);
        var archivedFile = Path.Combine(archivedDir, "notes.txt");
        File.WriteAllText(archivedFile, "older-version");

        string? openedPath = null;
        var vm = new FileHistoryViewModel(
            provider,
            new FileHistoryService(),
            openFileAction: p => openedPath = p,
            revealFileAction: _ => { });

        await vm.RefreshAsync();

        Assert.Equal("2", vm.TotalTrackedFilesDisplay);
        Assert.Equal("1", vm.TotalArchivedVersionsDisplay);
        Assert.Equal("1", vm.ActiveArchiveDaysDisplay);
        Assert.NotNull(vm.SelectedNode);
        Assert.Equal("notes.txt", vm.SelectedNode!.Name);
        Assert.Equal("Changed 1 time across 1 day", vm.SelectedFileChangeHeadline);

        var archivedRow = Assert.Single(vm.SelectedFileVersions, v => v.IsArchived);
        Assert.True(archivedRow.ViewFileCommand.CanExecute(null));
        archivedRow.ViewFileCommand.Execute(null);
        Assert.Equal(archivedFile, openedPath);

        // Filter to changed only
        vm.ShowOnlyChangedFiles = true;
        Assert.Single(vm.TreeNodes);
        Assert.Equal("notes.txt", vm.TreeNodes[0].Name);

        // Search filter
        vm.ShowOnlyChangedFiles = false;
        vm.SearchQuery = "static";
        Assert.Single(vm.TreeNodes);
        Assert.Equal("static.txt", vm.TreeNodes[0].Name);

        // Restore Copy appends _archive_<yyyy-MM-dd> into the same folder in source & destination
        vm.SearchQuery = string.Empty;
        var notesNode = Assert.Single(vm.TreeNodes, n => n.Name == "notes.txt");
        vm.SelectedNode = notesNode;
        var archivedToRestore = Assert.Single(vm.SelectedFileVersions, v => v.IsArchived);

        RestoreArchiveResult? restoredResult = null;
        vm.ArchiveRestored += (_, r) => restoredResult = r;
        archivedToRestore.RestoreCopyCommand.Execute(null);

        Assert.NotNull(restoredResult);
        Assert.Equal("notes_archive_2026-12-12.txt", restoredResult!.RestoredFileName);
        Assert.True(File.Exists(Path.Combine(config.MockSourcePath, "notes_archive_2026-12-12.txt")));
        Assert.True(File.Exists(Path.Combine(config.MockDestinationPath, "notes_archive_2026-12-12.txt")));
        Assert.Equal("older-version", File.ReadAllText(Path.Combine(config.MockSourcePath, "notes_archive_2026-12-12.txt")));
        Assert.True(archivedToRestore.CanShowSingleRestoreCopy);
        Assert.False(archivedToRestore.CanShowSplitRestore);
    }

    [Fact]
    public async Task MissingFile_SplitsRestoreButtons_And_RestoreOriginalRestoresExactName()
    {
        var configService = new VaultConfigService(_tempRoot);
        var config = configService.LoadOrCreate();
        var provider = new MockFolderDriveProvider(config);

        var archivedSubdir = Path.Combine(config.MockDestinationPath, "_Archive", "2026-12-18", "Photos");
        Directory.CreateDirectory(archivedSubdir);
        var archivedFile = Path.Combine(archivedSubdir, "sunset_102030400.txt");
        File.WriteAllText(archivedFile, "missing-content");

        var historyService = new FileHistoryService();
        var vm = new FileHistoryViewModel(provider, historyService);
        await vm.RefreshAsync();

        var photosDir = Assert.Single(vm.TreeNodes, n => n.IsDirectory && n.Name == "Photos");
        var missingNode = Assert.Single(photosDir.Children, n => n.Name == "sunset.txt");
        vm.SelectedNode = missingNode;

        Assert.NotNull(vm.PreviewedVersion);
        Assert.Equal(archivedFile, vm.PreviewFilePath);

        var missingVersion = Assert.Single(vm.SelectedFileVersions);
        Assert.True(missingVersion.IsOriginalMissing);
        Assert.True(missingVersion.CanShowSplitRestore);
        Assert.False(missingVersion.CanShowSingleRestoreCopy);
        Assert.True(missingVersion.RestoreCopyCommand.CanExecute(null));
        Assert.True(missingVersion.RestoreOriginalCommand.CanExecute(null));

        missingVersion.RestoreOriginalCommand.Execute(null);

        var expectedSrc = Path.Combine(config.MockSourcePath, "Photos", "sunset.txt");
        var expectedDst = Path.Combine(config.MockDestinationPath, "Photos", "sunset.txt");
        Assert.True(File.Exists(expectedSrc));
        Assert.True(File.Exists(expectedDst));
        Assert.Equal("missing-content", File.ReadAllText(expectedSrc));

        // Guard prevents overwriting an already-present original file
        var entry = new FileVersionEntry
        {
            FullPath = archivedFile,
            FileName = Path.GetFileName(archivedFile),
            IsArchived = true,
            ArchiveDate = new DateOnly(2026, 12, 18),
            LastModifiedUtc = DateTime.UtcNow,
            SizeBytes = 15
        };

        Assert.Throws<InvalidOperationException>(() =>
            historyService.RestoreOriginalFileToFolder(
                Path.Combine("Photos", "sunset.txt"),
                entry,
                config.MockSourcePath,
                config.MockDestinationPath));
    }

    [Fact]
    public async Task OsFilePreviewService_LoadsTextAndValidPngPreviewsSafely()
    {
        Directory.CreateDirectory(_tempRoot);
        var txtPath = Path.Combine(_tempRoot, "readme.md");
        File.WriteAllText(txtPath, "# Pip-Boy Log\nPreview test line");

        var textPreview = await PeytonVault.Services.OsFilePreviewService.LoadPreviewAsync(txtPath);
        Assert.Equal(PeytonVault.Services.FilePreviewKind.Text, textPreview.Kind);
        Assert.Contains("Pip-Boy Log", textPreview.TextContent);

        // 1x1 valid PNG bytes
        var pngBytes = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");
        var pngPath = Path.Combine(_tempRoot, "pixel.png");
        File.WriteAllBytes(pngPath, pngBytes);

        var imgPreview = await PeytonVault.Services.OsFilePreviewService.LoadPreviewAsync(pngPath);
        Assert.Equal(PeytonVault.Services.FilePreviewKind.Image, imgPreview.Kind);
        Assert.NotNull(imgPreview.Image);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
