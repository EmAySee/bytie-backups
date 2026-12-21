using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using PeytonVault.Core.Drives;
using PeytonVault.Core.History;

namespace PeytonVault.Mac.ViewModels;

public sealed class FileTreeNodeViewModel : ObservableObject
{
    private bool _isExpanded;
    private bool _isSelected;

    public FileTreeNodeViewModel(FileHistoryNode model, IEnumerable<FileTreeNodeViewModel> children)
    {
        Model = model;
        Children = new ObservableCollection<FileTreeNodeViewModel>(children);
        _isExpanded = model.IsDirectory && (model.ChangeCount > 0 || Children.Count <= 12);
    }

    public FileHistoryNode Model { get; }

    public ObservableCollection<FileTreeNodeViewModel> Children { get; }

    public string Name => Model.Name;

    public string RelativePath => Model.RelativePath;

    public bool IsDirectory => Model.IsDirectory;

    public bool IsDeletedFromVault => Model.IsDeletedFromVault;

    public int ChangeCount => Model.ChangeCount;

    public int DistinctArchiveDaysCount => Model.DistinctArchiveDaysCount;

    public bool HasChanges => ChangeCount > 0;

    public string BadgeText
    {
        get
        {
            if (IsDirectory)
            {
                return ChangeCount > 0
                    ? $"{ChangeCount} change{(ChangeCount == 1 ? string.Empty : "s")}"
                    : $"{Model.TotalFilesCount} file{(Model.TotalFilesCount == 1 ? string.Empty : "s")}";
            }

            if (ChangeCount > 0)
            {
                var days = DistinctArchiveDaysCount;
                return $"{ChangeCount}× • {days}d";
            }

            return "Current";
        }
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class FileVersionItemViewModel : ObservableObject
{
    private bool _isPreviewed;

    public FileVersionItemViewModel(
        string logicalRelativePath,
        FileVersionEntry entry,
        Action<string> openFileAction,
        Action<string> revealFileAction,
        Action<string, FileVersionEntry>? restoreFileAction = null,
        bool isOriginalMissing = false,
        Action<string, FileVersionEntry>? restoreOriginalAction = null)
    {
        LogicalRelativePath = logicalRelativePath;
        Entry = entry;
        IsOriginalMissing = entry.IsArchived && isOriginalMissing;
        ViewFileCommand = new RelayCommand(() => openFileAction(entry.FullPath), () => File.Exists(entry.FullPath));
        RevealInExplorerCommand = new RelayCommand(() => revealFileAction(entry.FullPath), () => File.Exists(entry.FullPath));
        RestoreCopyCommand = new RelayCommand(
            () => restoreFileAction?.Invoke(logicalRelativePath, entry),
            () => entry.IsArchived && restoreFileAction is not null && File.Exists(entry.FullPath));
        RestoreOriginalCommand = new RelayCommand(
            () => restoreOriginalAction?.Invoke(logicalRelativePath, entry),
            () => IsOriginalMissing && restoreOriginalAction is not null && File.Exists(entry.FullPath));

        KindText = entry.IsArchived ? "Archived" : "Current";
        DateText = entry.IsArchived && entry.ArchiveDate.HasValue
            ? entry.ArchiveDate.Value.ToString("yyyy-MM-dd")
            : "Active in Vault";
        ModifiedText = entry.LastModifiedUtc.ToLocalTime().ToString("MMM d, yyyy h:mm:ss tt");
        SizeText = FormatSize(entry.SizeBytes);
        FileName = entry.FileName;
        FullPath = entry.FullPath;
        IsArchived = entry.IsArchived;
    }

    public string LogicalRelativePath { get; }

    public FileVersionEntry Entry { get; }

    public bool IsArchived { get; }

    public bool IsOriginalMissing { get; }

    public bool CanShowSplitRestore => IsArchived && IsOriginalMissing;

    public bool CanShowSingleRestoreCopy => IsArchived && !IsOriginalMissing;

    public bool IsPreviewed
    {
        get => _isPreviewed;
        set => SetProperty(ref _isPreviewed, value);
    }

    public string KindText { get; }

    public string DateText { get; }

    public string ModifiedText { get; }

    public string SizeText { get; }

    public string FileName { get; }

    public string FullPath { get; }

    public ICommand ViewFileCommand { get; }

    public ICommand RevealInExplorerCommand { get; }

    public ICommand RestoreCopyCommand { get; }

    public ICommand RestoreOriginalCommand { get; }

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double val = Math.Max(0, bytes);
        var idx = 0;
        while (val >= 1024.0 && idx < units.Length - 1)
        {
            val /= 1024.0;
            idx++;
        }

        return idx == 0 ? $"{val:0} B" : $"{val:0.0} {units[idx]}";
    }
}

public sealed class FileHistoryViewModel : ObservableObject
{
    private IDriveProvider _driveProvider;
    private readonly FileHistoryService _historyService;
    private readonly Action<string> _openFileAction;
    private readonly Action<string> _revealFileAction;

    private VaultFileHistoryReport _latestReport = new();
    private CancellationTokenSource? _loadCts;
    private bool _isLoading;
    private string _searchQuery = string.Empty;
    private bool _showOnlyChangedFiles;
    private FileTreeNodeViewModel? _selectedNode;

    private string _totalTrackedFilesDisplay = "0";
    private string _totalArchivedVersionsDisplay = "0";
    private string _activeArchiveDaysDisplay = "0";
    private string _filesWithChangesDisplay = "0 changed";

    private string _selectedFileTitle = "Select a file from the tree";
    private string _selectedFilePath = "Choose any file on the left to inspect its backup timeline and open archived snapshots.";
    private string _selectedFileChangeHeadline = string.Empty;
    private string _selectedFileDaysBreakdown = string.Empty;
    private bool _hasSelectedFile;
    private FileVersionItemViewModel? _previewedVersion;
    private string? _statusError;
    private string? _restoreStatusMessage;

    public FileHistoryViewModel(
        IDriveProvider driveProvider,
        FileHistoryService historyService,
        Action<string>? openFileAction = null,
        Action<string>? revealFileAction = null)
    {
        _driveProvider = driveProvider ?? throw new ArgumentNullException(nameof(driveProvider));
        _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));
        _openFileAction = openFileAction ?? PlatformOpenFile;
        _revealFileAction = revealFileAction ?? PlatformRevealFile;

        RefreshCommand = new AsyncRelayCommand(ct => RefreshAsync(ct));
        OpenArchiveRootCommand = new RelayCommand(OpenArchiveRoot, () => !string.IsNullOrWhiteSpace(_latestReport.ArchiveRootPath) && Directory.Exists(_latestReport.ArchiveRootPath));
        ToggleOnlyChangedCommand = new RelayCommand(() => ShowOnlyChangedFiles = !ShowOnlyChangedFiles);
        SelectPreviewVersionCommand = new RelayCommand<FileVersionItemViewModel>(item =>
        {
            if (item is not null)
            {
                PreviewedVersion = item;
            }
        });
    }

    public event EventHandler<RestoreArchiveResult>? ArchiveRestored;

    public void UpdateDriveProvider(IDriveProvider driveProvider)
    {
        _driveProvider = driveProvider ?? throw new ArgumentNullException(nameof(driveProvider));
    }

    public ObservableCollection<FileTreeNodeViewModel> TreeNodes { get; } = [];

    public ObservableCollection<FileVersionItemViewModel> SelectedFileVersions { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand OpenArchiveRootCommand { get; }

    public RelayCommand ToggleOnlyChangedCommand { get; }

    public RelayCommand<FileVersionItemViewModel> SelectPreviewVersionCommand { get; }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                RebuildFilteredTree();
            }
        }
    }

    public bool ShowOnlyChangedFiles
    {
        get => _showOnlyChangedFiles;
        set
        {
            if (SetProperty(ref _showOnlyChangedFiles, value))
            {
                RebuildFilteredTree();
            }
        }
    }

    public FileTreeNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (SetProperty(ref _selectedNode, value))
            {
                PopulateSelectedInspector(value);
            }
        }
    }

    public string TotalTrackedFilesDisplay
    {
        get => _totalTrackedFilesDisplay;
        private set => SetProperty(ref _totalTrackedFilesDisplay, value);
    }

    public string TotalArchivedVersionsDisplay
    {
        get => _totalArchivedVersionsDisplay;
        private set => SetProperty(ref _totalArchivedVersionsDisplay, value);
    }

    public string ActiveArchiveDaysDisplay
    {
        get => _activeArchiveDaysDisplay;
        private set => SetProperty(ref _activeArchiveDaysDisplay, value);
    }

    public string FilesWithChangesDisplay
    {
        get => _filesWithChangesDisplay;
        private set => SetProperty(ref _filesWithChangesDisplay, value);
    }

    public bool HasSelectedFile
    {
        get => _hasSelectedFile;
        private set => SetProperty(ref _hasSelectedFile, value);
    }

    public string SelectedFileTitle
    {
        get => _selectedFileTitle;
        private set => SetProperty(ref _selectedFileTitle, value);
    }

    public string SelectedFilePath
    {
        get => _selectedFilePath;
        private set => SetProperty(ref _selectedFilePath, value);
    }

    public string SelectedFileChangeHeadline
    {
        get => _selectedFileChangeHeadline;
        private set => SetProperty(ref _selectedFileChangeHeadline, value);
    }

    public string SelectedFileDaysBreakdown
    {
        get => _selectedFileDaysBreakdown;
        private set => SetProperty(ref _selectedFileDaysBreakdown, value);
    }

    public string? StatusError
    {
        get => _statusError;
        private set => SetProperty(ref _statusError, value);
    }

    public string? RestoreStatusMessage
    {
        get => _restoreStatusMessage;
        private set => SetProperty(ref _restoreStatusMessage, value);
    }

    public FileVersionItemViewModel? PreviewedVersion
    {
        get => _previewedVersion;
        set
        {
            if (Equals(_previewedVersion, value))
            {
                return;
            }

            if (_previewedVersion is not null)
            {
                _previewedVersion.IsPreviewed = false;
            }

            _previewedVersion = value;

            if (_previewedVersion is not null)
            {
                _previewedVersion.IsPreviewed = true;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(PreviewFilePath));
            OnPropertyChanged(nameof(PreviewHeaderText));
        }
    }

    public string? PreviewFilePath => PreviewedVersion?.FullPath;

    public string PreviewHeaderText => PreviewedVersion is null
        ? "[ FILE PREVIEW // SELECT A FILE ]"
        : $"[ FILE PREVIEW // {PreviewedVersion.FileName} • {PreviewedVersion.DateText} ]";

    public string RevealButtonLabel => OperatingSystem.IsMacOS() ? "Finder" : "Folder";

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _loadCts.Token;

        IsLoading = true;
        StatusError = null;

        try
        {
            if (!_driveProvider.IsDestinationConnected || string.IsNullOrWhiteSpace(_driveProvider.DestinationRootPath))
            {
                _latestReport = new VaultFileHistoryReport();
                UpdateSummaryCards();
                RebuildFilteredTree();
                StatusError = "Destination drive is disconnected. Connect it to inspect backed-up files and _Archive history.";
                return;
            }

            _latestReport = await _historyService.BuildReportAsync(_driveProvider.DestinationRootPath, token);
            UpdateSummaryCards();
            RebuildFilteredTree();
            OpenArchiveRootCommand.RaiseCanExecuteChanged();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateSummaryCards()
    {
        TotalTrackedFilesDisplay = _latestReport.TotalTrackedFiles.ToString();
        TotalArchivedVersionsDisplay = _latestReport.TotalArchivedVersions.ToString();
        ActiveArchiveDaysDisplay = _latestReport.ActiveArchiveDaysCount.ToString();
        FilesWithChangesDisplay = $"{_latestReport.FilesWithChanges} file{(_latestReport.FilesWithChanges == 1 ? string.Empty : "s")} with history";
    }

    private void RebuildFilteredTree()
    {
        var previousSelectedPath = SelectedNode?.RelativePath;
        TreeNodes.Clear();

        var query = SearchQuery?.Trim() ?? string.Empty;
        var filteredRoots = FilterNodes(_latestReport.RootNodes, query, ShowOnlyChangedFiles);

        foreach (var node in filteredRoots)
        {
            TreeNodes.Add(node);
        }

        FileTreeNodeViewModel? targetSelection = null;
        if (!string.IsNullOrWhiteSpace(previousSelectedPath))
        {
            targetSelection = FindNodeByPath(TreeNodes, previousSelectedPath);
        }

        targetSelection ??= FindFirstFileNode(TreeNodes, preferChanged: true);

        if (targetSelection is not null)
        {
            targetSelection.IsSelected = true;
            SelectedNode = targetSelection;
        }
        else
        {
            SelectedNode = null;
        }
    }

    private void PopulateSelectedInspector(FileTreeNodeViewModel? node)
    {
        SelectedFileVersions.Clear();
        StatusError = null;

        if (node is null || node.IsDirectory)
        {
            HasSelectedFile = false;
            PreviewedVersion = null;
            SelectedFileTitle = node?.IsDirectory == true ? node.Name : "Select a file from the tree";
            SelectedFilePath = node?.IsDirectory == true
                ? $"{node.RelativePath} • {node.Model.TotalFilesCount} file(s), {node.ChangeCount} archived change(s)"
                : "Choose any file on the left to inspect its backup timeline and open archived snapshots.";
            SelectedFileChangeHeadline = string.Empty;
            SelectedFileDaysBreakdown = string.Empty;
            return;
        }

        HasSelectedFile = true;
        SelectedFileTitle = node.Name;
        SelectedFilePath = node.RelativePath;

        var changes = node.ChangeCount;
        var days = node.DistinctArchiveDaysCount;

        SelectedFileChangeHeadline = changes switch
        {
            0 => "No archived changes yet — 1 current copy in vault",
            1 when node.IsDeletedFromVault => "Deleted from source — 1 archived snapshot preserved",
            > 1 when node.IsDeletedFromVault => $"Deleted from source — {changes} archived snapshots across {days} day{(days == 1 ? string.Empty : "s")}",
            _ => $"Changed {changes} time{(changes == 1 ? string.Empty : "s")} across {days} day{(days == 1 ? string.Empty : "s")}"
        };

        if (node.Model.DistinctArchiveDates.Count > 0)
        {
            var dates = string.Join("  •  ", node.Model.DistinctArchiveDates.Select(d => d.ToString("MMM d, yyyy")));
            SelectedFileDaysBreakdown = $"Archive dates: {dates}";
        }
        else
        {
            SelectedFileDaysBreakdown = "No dated snapshots in _Archive yet";
        }

        foreach (var version in node.Model.AllVersionsNewestFirst)
        {
            SelectedFileVersions.Add(new FileVersionItemViewModel(
                node.RelativePath,
                version,
                OpenFileSafe,
                RevealFileSafe,
                RestoreVersionSafe,
                node.IsDeletedFromVault,
                RestoreOriginalVersionSafe));
        }

        PreviewedVersion = SelectedFileVersions.FirstOrDefault();
    }

    private void OpenFileSafe(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            StatusError = $"File no longer exists at {path}.";
            return;
        }

        try
        {
            _openFileAction(path);
        }
        catch (Exception ex)
        {
            StatusError = $"Could not open file: {ex.Message}";
        }
    }

    private void RevealFileSafe(string path)
    {
        if (!File.Exists(path))
        {
            StatusError = $"File no longer exists at {path}.";
            return;
        }

        try
        {
            _revealFileAction(path);
        }
        catch (Exception ex)
        {
            StatusError = $"Could not reveal file: {ex.Message}";
        }
    }

    private void RestoreVersionSafe(string logicalRelativePath, FileVersionEntry entry)
    {
        StatusError = null;
        RestoreStatusMessage = null;

        try
        {
            var result = _historyService.RestoreArchivedFileToFolder(
                logicalRelativePath,
                entry,
                _driveProvider.SourceRootPath,
                _driveProvider.DestinationRootPath);

            RestoreStatusMessage = $"Restored copy \"{result.RestoredFileName}\" into the same folder so it sorts alongside the original.";
            ArchiveRestored?.Invoke(this, result);
            _ = RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusError = $"Could not restore archive copy: {ex.Message}";
        }
    }

    private void RestoreOriginalVersionSafe(string logicalRelativePath, FileVersionEntry entry)
    {
        StatusError = null;
        RestoreStatusMessage = null;

        try
        {
            var result = _historyService.RestoreOriginalFileToFolder(
                logicalRelativePath,
                entry,
                _driveProvider.SourceRootPath,
                _driveProvider.DestinationRootPath);

            RestoreStatusMessage = $"Restored original file \"{result.RestoredFileName}\" back to its folder.";
            ArchiveRestored?.Invoke(this, result);
            _ = RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusError = $"Could not restore original file: {ex.Message}";
        }
    }

    private void OpenArchiveRoot()
    {
        if (!string.IsNullOrWhiteSpace(_latestReport.ArchiveRootPath) && Directory.Exists(_latestReport.ArchiveRootPath))
        {
            OpenFileSafe(_latestReport.ArchiveRootPath);
        }
    }

    private static List<FileTreeNodeViewModel> FilterNodes(
        IReadOnlyList<FileHistoryNode> models,
        string query,
        bool onlyChanged)
    {
        var result = new List<FileTreeNodeViewModel>();

        foreach (var model in models)
        {
            if (model.IsDirectory)
            {
                var filteredChildren = FilterNodes(model.Children, query, onlyChanged);
                if (filteredChildren.Count > 0)
                {
                    var vm = new FileTreeNodeViewModel(model, filteredChildren);
                    if (!string.IsNullOrEmpty(query) || onlyChanged)
                    {
                        vm.IsExpanded = true;
                    }

                    result.Add(vm);
                }
            }
            else
            {
                if (onlyChanged && model.ChangeCount == 0)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(query)
                    && !model.RelativePath.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !model.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                result.Add(new FileTreeNodeViewModel(model, []));
            }
        }

        return result;
    }

    private static FileTreeNodeViewModel? FindNodeByPath(IEnumerable<FileTreeNodeViewModel> nodes, string relativePath)
    {
        foreach (var node in nodes)
        {
            if (string.Equals(node.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase))
            {
                return node;
            }

            var childMatch = FindNodeByPath(node.Children, relativePath);
            if (childMatch is not null)
            {
                return childMatch;
            }
        }

        return null;
    }

    private static FileTreeNodeViewModel? FindFirstFileNode(IEnumerable<FileTreeNodeViewModel> nodes, bool preferChanged)
    {
        FileTreeNodeViewModel? fallback = null;

        foreach (var node in nodes)
        {
            if (!node.IsDirectory)
            {
                if (!preferChanged || node.ChangeCount > 0)
                {
                    return node;
                }

                fallback ??= node;
                continue;
            }

            var match = FindFirstFileNode(node.Children, preferChanged);
            if (match is not null)
            {
                return match;
            }

            fallback ??= FindFirstFileNode(node.Children, preferChanged: false);
        }

        return fallback;
    }

    public static void PlatformOpenFile(string fullPath)
    {
        if (OperatingSystem.IsMacOS())
        {
            Process.Start(new ProcessStartInfo("open", $"\"{fullPath}\"") { UseShellExecute = false });
        }
        else if (OperatingSystem.IsLinux())
        {
            Process.Start(new ProcessStartInfo("xdg-open", $"\"{fullPath}\"") { UseShellExecute = false });
        }
        else
        {
            Process.Start(new ProcessStartInfo { FileName = fullPath, UseShellExecute = true });
        }
    }

    public static void PlatformRevealFile(string fullPath)
    {
        if (OperatingSystem.IsMacOS())
        {
            Process.Start(new ProcessStartInfo("open", $"-R \"{fullPath}\"") { UseShellExecute = false });
        }
        else if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{fullPath}\"",
                UseShellExecute = true
            });
        }
        else
        {
            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                PlatformOpenFile(dir);
            }
        }
    }
}
