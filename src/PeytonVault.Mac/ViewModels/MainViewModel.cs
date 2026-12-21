using System.Collections.ObjectModel;
using PeytonVault.Core.Backup;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;
using PeytonVault.Core.Health;
using PeytonVault.Core.History;
using PeytonVault.Mac.Theming;

namespace PeytonVault.Mac.ViewModels;

public enum VerificationBannerTone
{
    Neutral,
    Success,
    Warning,
    Error
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly VaultConfigService _configService;
    private readonly VaultConfig _config;
    private IDriveProvider _driveProvider;
    private readonly BackupHistoryService _historyService;
    private readonly BackupEngine _backupEngine;
    private readonly TimeProvider _timeProvider;
    private readonly AutoStartService _autoStartService;

    private VaultHealthState _healthState;
    private string _healthBadgeText = "Healthy";
    private string _healthSubtitle = string.Empty;
    private bool _isSourceConnected;
    private bool _isDestinationConnected;
    private string _sourcePathDisplay = "Not connected";
    private string _destinationPathDisplay = "Not connected";
    private string _sourceStatusText = "Disconnected";
    private string _destinationStatusText = "Disconnected";
    private string _simulateConnectionButtonText = "Simulate Disconnect";

    private bool _isSyncing;
    private double _progressPercent;
    private bool _isProgressIndeterminate;
    private string _progressStageText = "Idle — ready to verify and sync";
    private string _currentFileDisplay = "No active file";
    private string _filesProgressDisplay = "0 / 0 files";
    private string _speedDisplay = "--";
    private string _etaDisplay = "--";
    private string _verifiedCountDisplay = "0 verified";

    private VerificationBannerTone _verificationTone = VerificationBannerTone.Neutral;
    private string _verificationSummaryTitle = "Vault Ready";
    private string _verificationSummaryDetail = "Run a backup to sync files and verify every copied stream with XxHash64.";

    private string _streakDisplay = "0";
    private string _streakSubtext = "On-time streak";
    private string _lastBackupDisplay = "Never";
    private string _lastBackupExactDisplay = "No verified backup yet";
    private string _freeSpaceDisplay = "--";
    private string _freeSpaceSubtext = "Destination free space";
    private int _totalProtectedFiles;
    private VaultTheme _selectedTheme;
    private bool _isHistoryViewActive;
    private bool _isSettingsViewActive;
    private bool _isCelebrating;
    private string _weeklyStreakDisplay = "0 weeks";
    private string _longestStreakDisplay = "Best: 0 wks";
    private string _rankTitleDisplay = "Vault Rookie";
    private IReadOnlyList<DataFootprintPoint> _dataHistoryPoints = [];
    private string _dataFootprintSummary = "0 B protected";
    private bool _isAutoStartEnabled;
    private bool _isInitialized;
    private bool _lastObservedSourceConnected;
    private bool _lastObservedDestinationConnected;
    private CancellationTokenSource? _celebrateCts;

    public MainViewModel(
        VaultConfigService configService,
        VaultConfig config,
        IDriveProvider driveProvider,
        BackupHistoryService historyService,
        BackupEngine backupEngine,
        TimeProvider? timeProvider = null,
        FileHistoryService? fileHistoryService = null,
        AutoStartService? autoStartService = null)
    {
        _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _driveProvider = driveProvider ?? throw new ArgumentNullException(nameof(driveProvider));
        _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));
        _backupEngine = backupEngine ?? throw new ArgumentNullException(nameof(backupEngine));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _autoStartService = autoStartService ?? new AutoStartService();
        _isAutoStartEnabled = _autoStartService.IsEnabled();
        _selectedTheme = ThemeService.GetTheme(_config.ThemeId);

        FileHistory = new FileHistoryViewModel(
            _driveProvider,
            fileHistoryService ?? new FileHistoryService());
        FileHistory.ArchiveRestored += OnArchiveRestored;
        Settings = new SettingsViewModel(_configService, _config, ReloadDriveProvider);

        BackUpNowCommand = new AsyncRelayCommand(ExecuteBackupAsync, CanStartBackup);
        CancelBackupCommand = new RelayCommand(() => BackUpNowCommand.Cancel(), () => IsSyncing);
        EjectDestinationCommand = new RelayCommand(ExecuteEjectDestination, CanEjectDestination);
        Snooze24HoursCommand = new RelayCommand(ExecuteSnooze24Hours, () => !IsSyncing);
        ToggleMockConnectionCommand = new RelayCommand(ExecuteToggleMockConnection, () => UseMockDrives && !IsSyncing);
        OpenSourceFolderCommand = new RelayCommand(() => OpenFolder(_driveProvider.SourceRootPath), () => IsSourceConnected);
        OpenDestinationFolderCommand = new RelayCommand(() => OpenFolder(_driveProvider.DestinationRootPath), () => IsDestinationConnected);
        ShowConsoleViewCommand = new RelayCommand(() => SetActiveTab(isHistory: false, isSettings: false));
        ShowHistoryViewCommand = new RelayCommand(() =>
        {
            SetActiveTab(isHistory: true, isSettings: false);
            _ = FileHistory.RefreshAsync();
        });
        ShowSettingsViewCommand = new RelayCommand(() =>
        {
            SetActiveTab(isHistory: false, isSettings: true);
            Settings.RefreshConnectedDrives();
        });
        SelectThemeCommand = new RelayCommand<VaultTheme>(theme =>
        {
            if (theme is not null)
            {
                SelectedTheme = theme;
            }
        });
        ToggleAutoStartCommand = new RelayCommand(ExecuteToggleAutoStart);

        _driveProvider.StateChanged += OnDriveProviderStateChanged;

        RefreshAllState();
        _lastObservedSourceConnected = IsSourceConnected;
        _lastObservedDestinationConnected = IsDestinationConnected;
        _isInitialized = true;
    }

    public event EventHandler? AutoOpenRequested;

    public AsyncRelayCommand BackUpNowCommand { get; }
    public RelayCommand CancelBackupCommand { get; }
    public RelayCommand EjectDestinationCommand { get; }
    public RelayCommand Snooze24HoursCommand { get; }
    public RelayCommand ToggleMockConnectionCommand { get; }
    public RelayCommand OpenSourceFolderCommand { get; }
    public RelayCommand OpenDestinationFolderCommand { get; }
    public RelayCommand ShowConsoleViewCommand { get; }
    public RelayCommand ShowHistoryViewCommand { get; }
    public RelayCommand ShowSettingsViewCommand { get; }
    public RelayCommand ToggleAutoStartCommand { get; }
    public RelayCommand<VaultTheme> SelectThemeCommand { get; }

    public bool IsAutoStartEnabled
    {
        get => _isAutoStartEnabled;
        private set
        {
            if (SetProperty(ref _isAutoStartEnabled, value))
            {
                OnPropertyChanged(nameof(AutoStartButtonText));
            }
        }
    }

    public string AutoStartButtonText => IsAutoStartEnabled
        ? "Start at Login: On"
        : "Start at Login: Off";

    private void ExecuteToggleAutoStart()
    {
        var target = !IsAutoStartEnabled;
        if (_autoStartService.SetEnabled(target))
        {
            IsAutoStartEnabled = _autoStartService.IsEnabled();
        }
    }

    public FileHistoryViewModel FileHistory { get; }

    public SettingsViewModel Settings { get; }

    public ObservableCollection<BackupHistoryItemViewModel> RecentRuns { get; } = [];

    public ObservableCollection<VaultBadge> RewardBadges { get; } = [];

    public IReadOnlyList<VaultTheme> AvailableThemes => ThemeService.AllThemes;

    public VaultTheme SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (value is null || Equals(_selectedTheme, value))
            {
                return;
            }

            _selectedTheme = value;
            _config.ThemeId = value.Id;
            _configService.Save(_config);
            ThemeService.ApplyTheme(value.Id);
            OnPropertyChanged();
        }
    }

    public bool IsHistoryViewActive
    {
        get => _isHistoryViewActive;
        set
        {
            if (value)
            {
                SetActiveTab(isHistory: true, isSettings: false);
            }
            else
            {
                SetActiveTab(isHistory: false, isSettings: _isSettingsViewActive);
            }
        }
    }

    public bool IsSettingsViewActive
    {
        get => _isSettingsViewActive;
        set
        {
            if (value)
            {
                SetActiveTab(isHistory: false, isSettings: true);
            }
            else
            {
                SetActiveTab(isHistory: _isHistoryViewActive, isSettings: false);
            }
        }
    }

    public bool IsConsoleViewActive => !IsHistoryViewActive && !IsSettingsViewActive;

    private void SetActiveTab(bool isHistory, bool isSettings)
    {
        var historyChanged = _isHistoryViewActive != isHistory;
        var settingsChanged = _isSettingsViewActive != isSettings;
        if (!historyChanged && !settingsChanged)
        {
            return;
        }

        _isHistoryViewActive = isHistory;
        _isSettingsViewActive = isSettings;

        if (historyChanged)
        {
            OnPropertyChanged(nameof(IsHistoryViewActive));
        }

        if (settingsChanged)
        {
            OnPropertyChanged(nameof(IsSettingsViewActive));
        }

        OnPropertyChanged(nameof(IsConsoleViewActive));
    }

    private void ReloadDriveProvider()
    {
        if (IsSyncing)
        {
            return;
        }

        _driveProvider.StateChanged -= OnDriveProviderStateChanged;
        _driveProvider = DriveProviderFactory.Create(_config);
        _driveProvider.StateChanged += OnDriveProviderStateChanged;

        FileHistory.UpdateDriveProvider(_driveProvider);
        OnPropertyChanged(nameof(UseMockDrives));
        OnPropertyChanged(nameof(DriveModeLabel));
        _lastObservedSourceConnected = _driveProvider.IsSourceConnected;
        _lastObservedDestinationConnected = _driveProvider.IsDestinationConnected;
        RefreshAllState();
    }

    public void NotifyHardwareTopologyChanged(bool isArrival)
    {
        if (isArrival)
        {
            _driveProvider.Refresh();
        }

        RefreshAllState();

        if (IsSettingsViewActive)
        {
            Settings.RefreshConnectedDrives();
        }
    }

    public bool UseMockDrives => _config.UseMockDrives;

    public string DriveModeLabel => _config.UseMockDrives ? "Mock Drives" : _driveProvider.ProviderName;

    public string ConfigPathDisplay => _configService.ConfigFilePath;

    public VaultHealthState HealthState
    {
        get => _healthState;
        private set => SetProperty(ref _healthState, value);
    }

    public string HealthBadgeText
    {
        get => _healthBadgeText;
        private set => SetProperty(ref _healthBadgeText, value);
    }

    public string HealthSubtitle
    {
        get => _healthSubtitle;
        private set => SetProperty(ref _healthSubtitle, value);
    }

    public bool IsSourceConnected
    {
        get => _isSourceConnected;
        private set => SetProperty(ref _isSourceConnected, value);
    }

    public bool IsDestinationConnected
    {
        get => _isDestinationConnected;
        private set => SetProperty(ref _isDestinationConnected, value);
    }

    public string SourcePathDisplay
    {
        get => _sourcePathDisplay;
        private set => SetProperty(ref _sourcePathDisplay, value);
    }

    public string DestinationPathDisplay
    {
        get => _destinationPathDisplay;
        private set => SetProperty(ref _destinationPathDisplay, value);
    }

    public string SourceStatusText
    {
        get => _sourceStatusText;
        private set => SetProperty(ref _sourceStatusText, value);
    }

    public string DestinationStatusText
    {
        get => _destinationStatusText;
        private set => SetProperty(ref _destinationStatusText, value);
    }

    public string SimulateConnectionButtonText
    {
        get => _simulateConnectionButtonText;
        private set => SetProperty(ref _simulateConnectionButtonText, value);
    }

    public bool IsSyncing
    {
        get => _isSyncing;
        private set
        {
            if (SetProperty(ref _isSyncing, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool IsCelebrating
    {
        get => _isCelebrating;
        private set => SetProperty(ref _isCelebrating, value);
    }

    public double ProgressPercent
    {
        get => _progressPercent;
        private set => SetProperty(ref _progressPercent, value);
    }

    public bool IsProgressIndeterminate
    {
        get => _isProgressIndeterminate;
        private set => SetProperty(ref _isProgressIndeterminate, value);
    }

    public string ProgressStageText
    {
        get => _progressStageText;
        private set => SetProperty(ref _progressStageText, value);
    }

    public string CurrentFileDisplay
    {
        get => _currentFileDisplay;
        private set => SetProperty(ref _currentFileDisplay, value);
    }

    public string FilesProgressDisplay
    {
        get => _filesProgressDisplay;
        private set => SetProperty(ref _filesProgressDisplay, value);
    }

    public string SpeedDisplay
    {
        get => _speedDisplay;
        private set => SetProperty(ref _speedDisplay, value);
    }

    public string EtaDisplay
    {
        get => _etaDisplay;
        private set => SetProperty(ref _etaDisplay, value);
    }

    public string VerifiedCountDisplay
    {
        get => _verifiedCountDisplay;
        private set => SetProperty(ref _verifiedCountDisplay, value);
    }

    public VerificationBannerTone VerificationTone
    {
        get => _verificationTone;
        private set => SetProperty(ref _verificationTone, value);
    }

    public string VerificationSummaryTitle
    {
        get => _verificationSummaryTitle;
        private set => SetProperty(ref _verificationSummaryTitle, value);
    }

    public string VerificationSummaryDetail
    {
        get => _verificationSummaryDetail;
        private set => SetProperty(ref _verificationSummaryDetail, value);
    }

    public string StreakDisplay
    {
        get => _streakDisplay;
        private set => SetProperty(ref _streakDisplay, value);
    }

    public string StreakSubtext
    {
        get => _streakSubtext;
        private set => SetProperty(ref _streakSubtext, value);
    }

    public string WeeklyStreakDisplay
    {
        get => _weeklyStreakDisplay;
        private set => SetProperty(ref _weeklyStreakDisplay, value);
    }

    public string LongestStreakDisplay
    {
        get => _longestStreakDisplay;
        private set => SetProperty(ref _longestStreakDisplay, value);
    }

    public string RankTitleDisplay
    {
        get => _rankTitleDisplay;
        private set => SetProperty(ref _rankTitleDisplay, value);
    }

    public IReadOnlyList<DataFootprintPoint> DataHistoryPoints
    {
        get => _dataHistoryPoints;
        private set => SetProperty(ref _dataHistoryPoints, value);
    }

    public string DataFootprintSummary
    {
        get => _dataFootprintSummary;
        private set => SetProperty(ref _dataFootprintSummary, value);
    }

    public string LastBackupDisplay
    {
        get => _lastBackupDisplay;
        private set => SetProperty(ref _lastBackupDisplay, value);
    }

    public string LastBackupExactDisplay
    {
        get => _lastBackupExactDisplay;
        private set => SetProperty(ref _lastBackupExactDisplay, value);
    }

    public string FreeSpaceDisplay
    {
        get => _freeSpaceDisplay;
        private set => SetProperty(ref _freeSpaceDisplay, value);
    }

    public string FreeSpaceSubtext
    {
        get => _freeSpaceSubtext;
        private set => SetProperty(ref _freeSpaceSubtext, value);
    }

    public int TotalProtectedFiles
    {
        get => _totalProtectedFiles;
        private set => SetProperty(ref _totalProtectedFiles, value);
    }

    public bool IsDefaultTone => VerificationTone == VerificationBannerTone.Neutral;
    public bool IsSuccessTone => VerificationTone == VerificationBannerTone.Success;
    public bool IsWarningTone => VerificationTone == VerificationBannerTone.Warning;
    public bool IsErrorTone => VerificationTone == VerificationBannerTone.Error;

    public bool IsHealthyState => HealthState == VaultHealthState.Healthy;
    public bool IsDueSoonState => HealthState == VaultHealthState.DueSoon;
    public bool IsOverdueState => HealthState == VaultHealthState.Overdue;
    public bool IsSyncingState => HealthState == VaultHealthState.Syncing;
    public bool IsDisconnectedState => HealthState == VaultHealthState.Disconnected;

    public void RefreshAllState()
    {
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        IsSourceConnected = _driveProvider.IsSourceConnected;
        IsDestinationConnected = _driveProvider.IsDestinationConnected;

        SourcePathDisplay = _driveProvider.SourceRootPath ?? "Not bound";
        DestinationPathDisplay = _driveProvider.DestinationRootPath ?? "Not bound";

        SourceStatusText = IsSourceConnected ? "Connected" : "Disconnected";
        DestinationStatusText = IsDestinationConnected ? "Connected" : "Disconnected";

        SimulateConnectionButtonText = (IsSourceConnected && IsDestinationConnected)
            ? "Simulate Disconnect"
            : "Simulate Reconnect";

        var mergedHistory = IsDestinationConnected
            ? _historyService.SyncConfigWithDrive(_config, _configService, _driveProvider.DestinationRootPath, nowUtc)
            : _historyService.LoadHistory();

        HealthState = VaultHealthService.EvaluateHealth(_config, _driveProvider, IsSyncing, nowUtc);
        OnPropertyChanged(nameof(IsHealthyState));
        OnPropertyChanged(nameof(IsDueSoonState));
        OnPropertyChanged(nameof(IsOverdueState));
        OnPropertyChanged(nameof(IsSyncingState));
        OnPropertyChanged(nameof(IsDisconnectedState));

        (HealthBadgeText, HealthSubtitle) = FormatHealthDisplay(HealthState, nowUtc);

        TotalProtectedFiles = _config.TotalProtectedFiles;
        UpdateLastBackupCard(nowUtc);
        UpdateFreeSpaceCard();
        LoadHistoryAndStreak(nowUtc, mergedHistory);

        RaiseCommandStates();

        if (_isInitialized)
        {
            var pluggedIn = !_config.UseMockDrives
                && ((!_lastObservedSourceConnected && IsSourceConnected)
                    || (!_lastObservedDestinationConnected && IsDestinationConnected));

            _lastObservedSourceConnected = IsSourceConnected;
            _lastObservedDestinationConnected = IsDestinationConnected;

            if (pluggedIn && _config.AutoOpenOnDrivePlugIn && !IsSyncing)
            {
                AutoOpenRequested?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public async Task ExecuteBackupAsync(CancellationToken cancellationToken)
    {
        if (!CanStartBackup())
        {
            return;
        }

        IsSyncing = true;
        IsProgressIndeterminate = true;
        ProgressPercent = 0;
        ProgressStageText = "Scanning drives...";
        CurrentFileDisplay = "Preparing file inventory...";
        FilesProgressDisplay = "0 / 0 files";
        SpeedDisplay = "--";
        EtaDisplay = "--";
        VerifiedCountDisplay = "0 verified";

        RefreshAllState();

        var progress = new Progress<BackupProgress>(ApplyProgress);

        try
        {
            var summary = await _backupEngine.RunBackupAsync(_config, _driveProvider, progress, cancellationToken);
            ApplyCompletedSummary(summary);
        }
        finally
        {
            IsSyncing = false;
            IsProgressIndeterminate = false;
            RefreshAllState();
            if (IsHistoryViewActive)
            {
                await FileHistory.RefreshAsync();
            }
        }
    }

    private void ApplyProgress(BackupProgress report)
    {
        IsProgressIndeterminate = report.TotalFiles == 0 && report.TotalBytes == 0 && IsSyncing;
        ProgressPercent = report.PercentComplete;
        ProgressStageText = report.Stage;
        CurrentFileDisplay = string.IsNullOrWhiteSpace(report.CurrentFile)
            ? report.Stage
            : report.CurrentFile;
        FilesProgressDisplay = $"{report.FilesCompleted} / {report.TotalFiles} files";
        SpeedDisplay = report.BytesPerSecond > 0 ? $"{FormatBytes((long)report.BytesPerSecond)}/s" : "--";
        EtaDisplay = report.EstimatedRemaining.HasValue ? FormatEta(report.EstimatedRemaining.Value) : "--";
        VerifiedCountDisplay = $"{report.VerifiedCount} verified";
    }

    private void ApplyCompletedSummary(BackupRunSummary summary)
    {
        switch (summary.Status)
        {
            case BackupRunStatus.Completed:
                ProgressPercent = 100;
                ProgressStageText = "Completed & verified";
                CurrentFileDisplay = "All changes synced";
                VerifiedCountDisplay = $"{summary.VerifiedCount} verified";
                SetTone(VerificationBannerTone.Success);

                if (summary.FilesCopied == 0 && summary.FilesArchived == 0)
                {
                    VerificationSummaryTitle = "Everything Up to Date";
                    VerificationSummaryDetail =
                        $"{summary.TotalProtectedFiles} protected file(s) already match source — no changes needed.";
                }
                else
                {
                    VerificationSummaryTitle = "Backup Verified with XxHash64";
                    var archivePart = summary.FilesArchived > 0 && !string.IsNullOrWhiteSpace(summary.ArchiveSubfolder)
                        ? $" • {summary.FilesArchived} archived to {summary.ArchiveSubfolder}"
                        : string.Empty;
                    VerificationSummaryDetail =
                        $"{summary.VerifiedCount} file(s) copied & hash-verified{archivePart} • {summary.TotalProtectedFiles} total protected.";
                }

                TriggerCelebration();
                break;

            case BackupRunStatus.Cancelled:
                ProgressStageText = "Backup cancelled";
                CurrentFileDisplay = "Cancelled by user";
                SetTone(VerificationBannerTone.Warning);
                VerificationSummaryTitle = "Backup Cancelled";
                VerificationSummaryDetail =
                    $"Stopped cleanly after verifying {summary.VerifiedCount} file(s). Partial temporary files were removed.";
                break;

            case BackupRunStatus.Failed:
                ProgressStageText = "Backup failed";
                CurrentFileDisplay = summary.ErrorMessage ?? "Error";
                SetTone(VerificationBannerTone.Error);
                VerificationSummaryTitle = "Backup Could Not Complete";
                VerificationSummaryDetail = summary.ErrorMessage ?? "An unexpected error occurred during backup.";
                break;
        }
    }

    private void SetTone(VerificationBannerTone tone)
    {
        VerificationTone = tone;
        OnPropertyChanged(nameof(IsDefaultTone));
        OnPropertyChanged(nameof(IsSuccessTone));
        OnPropertyChanged(nameof(IsWarningTone));
        OnPropertyChanged(nameof(IsErrorTone));
    }

    private bool CanStartBackup() =>
        !IsSyncing && _driveProvider.IsSourceConnected && _driveProvider.IsDestinationConnected;

    private bool CanEjectDestination() =>
        !IsSyncing && _driveProvider.IsDestinationConnected;

    private void ExecuteEjectDestination()
    {
        if (_driveProvider.EjectDestination())
        {
            SetTone(VerificationBannerTone.Neutral);
            VerificationSummaryTitle = "Destination Safely Ejected";
            VerificationSummaryDetail = _config.UseMockDrives
                ? "Simulated destination drive is now offline. Click \"Simulate Reconnect\" when ready."
                : "Destination volume has been safely ejected and can be unplugged.";
        }
        else
        {
            SetTone(VerificationBannerTone.Warning);
            VerificationSummaryTitle = "Safe Eject Unavailable";
            VerificationSummaryDetail = _config.UseMockDrives
                ? "Destination drive is already offline."
                : "Volume could not be ejected (check if Finder or another app has files open).";
        }

        RefreshAllState();
    }

    private void ExecuteSnooze24Hours()
    {
        var until = _timeProvider.GetUtcNow().UtcDateTime.AddHours(24);
        _config.SnoozedUntilUtc = until;
        _configService.Save(_config);

        SetTone(VerificationBannerTone.Neutral);
        VerificationSummaryTitle = "Reminders Snoozed for 24 Hours";
        VerificationSummaryDetail = $"Next reminder check resumes {until.ToLocalTime():MMM d, h:mm tt}.";

        RefreshAllState();
    }

    private void ExecuteToggleMockConnection()
    {
        if (_driveProvider is MockFolderDriveProvider mockProvider)
        {
            mockProvider.ToggleSimulatedConnection();
            RefreshAllState();
        }
    }

    private void OnDriveProviderStateChanged(object? sender, EventArgs e)
    {
        RefreshAllState();
    }

    private void LoadHistoryAndStreak(DateTime nowUtc, IReadOnlyList<BackupRunSummary> history)
    {
        var rewards = RewardService.Evaluate(_config, history, nowUtc);

        StreakDisplay = rewards.CurrentRunStreak == 1 ? "1 run" : $"{rewards.CurrentRunStreak} runs";
        WeeklyStreakDisplay = rewards.CurrentWeeklyStreak == 1 ? "1 week" : $"{rewards.CurrentWeeklyStreak} weeks";
        LongestStreakDisplay = $"Best: {rewards.LongestWeeklyStreak} wk{(rewards.LongestWeeklyStreak == 1 ? string.Empty : "s")} • {rewards.TotalCompletedBackups} total";
        StreakSubtext = $"{rewards.CurrentWeeklyStreak} wk streak • Best: {rewards.LongestWeeklyStreak} wk{(rewards.LongestWeeklyStreak == 1 ? string.Empty : "s")}";
        RankTitleDisplay = rewards.RankTitle;

        RewardBadges.Clear();
        foreach (var badge in rewards.Badges)
        {
            RewardBadges.Add(badge);
        }

        DataHistoryPoints = rewards.DataHistory;
        if (rewards.DataHistory.Count > 0)
        {
            var latest = rewards.DataHistory[^1];
            var deltaText = latest.ProtectedBytesDelta switch
            {
                > 0 => $" (+{FormatBytes(latest.ProtectedBytesDelta)} last run)",
                < 0 => $" (-{FormatBytes(Math.Abs(latest.ProtectedBytesDelta))} last run)",
                _ => " (no size change)"
            };
            DataFootprintSummary = $"{FormatBytes(latest.TotalProtectedBytes)} protected{deltaText}";
        }
        else
        {
            DataFootprintSummary = $"{FormatBytes(_config.TotalProtectedBytes)} protected";
        }

        RecentRuns.Clear();
        foreach (var item in history.OrderByDescending(h => h.CompletedUtc).Take(8))
        {
            RecentRuns.Add(new BackupHistoryItemViewModel(item));
        }
    }

    private void OnArchiveRestored(object? sender, RestoreArchiveResult result)
    {
        RewardService.GrantBadge(_config, "TimeTraveler");
        _configService.Save(_config);
        RefreshAllState();
    }

    private async void TriggerCelebration()
    {
        _celebrateCts?.Cancel();
        _celebrateCts?.Dispose();
        _celebrateCts = new CancellationTokenSource();
        var token = _celebrateCts.Token;

        IsCelebrating = true;
        try
        {
            await Task.Delay(3500, token);
            IsCelebrating = false;
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void UpdateLastBackupCard(DateTime nowUtc)
    {
        if (!_config.LastBackupUtc.HasValue)
        {
            LastBackupDisplay = "Never";
            LastBackupExactDisplay = "No verified backup recorded";
            return;
        }

        var lastUtc = _config.LastBackupUtc.Value;
        LastBackupDisplay = FormatRelativeAge(nowUtc - lastUtc);
        LastBackupExactDisplay = $"{lastUtc.ToLocalTime():MMM d, yyyy h:mm tt} • {_config.TotalProtectedFiles} files";
    }

    private void UpdateFreeSpaceCard()
    {
        if (!IsDestinationConnected)
        {
            FreeSpaceDisplay = "Offline";
            FreeSpaceSubtext = "Connect destination drive";
            return;
        }

        var freeBytes = _driveProvider.DestinationFreeBytes;
        FreeSpaceDisplay = FormatBytes(freeBytes);
        FreeSpaceSubtext = "Available on destination";
    }

    private (string Badge, string Subtitle) FormatHealthDisplay(VaultHealthState state, DateTime nowUtc)
    {
        return state switch
        {
            VaultHealthState.Syncing => ("Syncing", "Copying changes & verifying XxHash64 checksums"),
            VaultHealthState.Disconnected => ("Disconnected", "Connect both source and destination drives to back up"),
            VaultHealthState.Overdue => ("Overdue", _config.LastBackupUtc.HasValue
                ? $"Last backup exceeded {_config.ReminderIntervalDays}-day reminder window"
                : "No backup recorded yet — run your first backup"),
            VaultHealthState.DueSoon => ("Due Soon", $"Approaching your {_config.ReminderIntervalDays}-day backup reminder"),
            VaultHealthState.Healthy when _config.SnoozedUntilUtc.HasValue && _config.SnoozedUntilUtc.Value > nowUtc
                => ("Healthy (Snoozed)", $"Reminders snoozed until {_config.SnoozedUntilUtc.Value.ToLocalTime():MMM d, h:mm tt}"),
            VaultHealthState.Healthy => ("Healthy", "Vault drives connected and backup schedule on track"),
            _ => ("Healthy", string.Empty)
        };
    }

    private void RaiseCommandStates()
    {
        BackUpNowCommand.RaiseCanExecuteChanged();
        CancelBackupCommand.RaiseCanExecuteChanged();
        EjectDestinationCommand.RaiseCanExecuteChanged();
        Snooze24HoursCommand.RaiseCanExecuteChanged();
        ToggleMockConnectionCommand.RaiseCanExecuteChanged();
        OpenSourceFolderCommand.RaiseCanExecuteChanged();
        OpenDestinationFolderCommand.RaiseCanExecuteChanged();
    }

    private static void OpenFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return;
        }

        FileHistoryViewModel.PlatformOpenFile(path);
    }

    private static string FormatRelativeAge(TimeSpan age)
    {
        if (age < TimeSpan.FromMinutes(1))
        {
            return "Just now";
        }

        if (age < TimeSpan.FromHours(1))
        {
            var mins = (int)age.TotalMinutes;
            return $"{mins}m ago";
        }

        if (age < TimeSpan.FromDays(1))
        {
            var hours = (int)age.TotalHours;
            return $"{hours}h ago";
        }

        var days = (int)age.TotalDays;
        return days == 1 ? "1 day ago" : $"{days} days ago";
    }

    private static string FormatEta(TimeSpan eta)
    {
        if (eta <= TimeSpan.Zero)
        {
            return "00:00";
        }

        return eta.TotalHours >= 1.0
            ? eta.ToString(@"hh\:mm\:ss")
            : eta.ToString(@"mm\:ss");
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = Math.Max(0, bytes);
        var index = 0;

        while (value >= 1024.0 && index < units.Length - 1)
        {
            value /= 1024.0;
            index++;
        }

        return index == 0 ? $"{value:0} {units[index]}" : $"{value:0.0} {units[index]}";
    }

    public void Dispose()
    {
        _celebrateCts?.Cancel();
        _celebrateCts?.Dispose();
        FileHistory.ArchiveRestored -= OnArchiveRestored;
        _driveProvider.StateChanged -= OnDriveProviderStateChanged;
    }
}
