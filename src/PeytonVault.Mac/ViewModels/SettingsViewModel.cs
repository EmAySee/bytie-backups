using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Drives;

namespace PeytonVault.Mac.ViewModels;

public sealed class DiscoveredDriveItemViewModel
{
    private readonly RelayCommand _selectSourceCommand;
    private readonly RelayCommand _selectDestinationCommand;

    public DiscoveredDriveItemViewModel(
        DiscoveredDrive drive,
        Action<DiscoveredDrive> selectSourceAction,
        Action<DiscoveredDrive> selectDestinationAction,
        Func<bool> canSelectSource,
        Func<bool> canSelectDestination)
    {
        Drive = drive;
        RootPath = drive.RootPath;
        VolumeLabel = drive.VolumeLabel;
        BindingIdentifier = drive.BindingIdentifier;
        FileSystem = drive.FileSystem;
        DriveKind = drive.DriveKind;
        IsSystemDrive = drive.IsSystemDrive;
        SpaceSummary = $"{FormatBytes(drive.FreeBytes)} free / {FormatBytes(drive.TotalBytes)}";

        _selectSourceCommand = new RelayCommand(() => selectSourceAction(drive), canSelectSource);
        _selectDestinationCommand = new RelayCommand(() => selectDestinationAction(drive), canSelectDestination);
    }

    public DiscoveredDrive Drive { get; }

    public string RootPath { get; }
    public string VolumeLabel { get; }
    public string BindingIdentifier { get; }
    public string FileSystem { get; }
    public string DriveKind { get; }
    public bool IsSystemDrive { get; }
    public string SpaceSummary { get; }

    public ICommand BindAsSourceCommand => _selectSourceCommand;
    public ICommand BindAsDestinationCommand => _selectDestinationCommand;

    public void RefreshCommandStates()
    {
        _selectSourceCommand.RaiseCanExecuteChanged();
        _selectDestinationCommand.RaiseCanExecuteChanged();
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = Math.Max(0, bytes);
        var idx = 0;
        while (value >= 1024.0 && idx < units.Length - 1)
        {
            value /= 1024.0;
            idx++;
        }

        return idx == 0 ? $"{value:0} B" : $"{value:0.0} {units[idx]}";
    }
}

public sealed class SettingsViewModel : ObservableObject
{
    private const string ReplacementConfirmPhrase = "CHANGE";

    private readonly VaultConfigService _configService;
    private readonly VaultConfig _config;
    private readonly Action _onSettingsSaved;

    private bool _useMockDrives;
    private bool _autoOpenOnDrivePlugIn = true;
    private string _sourceVolumeSerial = string.Empty;
    private string _destinationVolumeSerial = string.Empty;
    private string _mockSourcePath = string.Empty;
    private string _mockDestinationPath = string.Empty;
    private int _reminderIntervalDays = 7;
    private string? _statusMessage;

    private bool _isSourceRebindUnlocked;
    private bool _isSourceRebindPanelOpen;
    private bool _confirmSourceReplacementChecked;
    private string _sourceRebindConfirmText = string.Empty;

    private bool _isDestinationRebindUnlocked;
    private bool _isDestinationRebindPanelOpen;
    private bool _confirmDestinationReplacementChecked;
    private string _destinationRebindConfirmText = string.Empty;

    public SettingsViewModel(
        VaultConfigService configService,
        VaultConfig config,
        Action onSettingsSaved)
    {
        _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _onSettingsSaved = onSettingsSaved ?? throw new ArgumentNullException(nameof(onSettingsSaved));

        RefreshDrivesCommand = new RelayCommand(RefreshConnectedDrives);
        SaveSettingsCommand = new RelayCommand(SaveGeneralSettings);
        ToggleDriveModeCommand = new RelayCommand(() =>
        {
            UseMockDrives = !UseMockDrives;
            SaveGeneralSettings();
        });

        SaveSourceBindingCommand = new RelayCommand(SaveSourceBinding, () => CanEditSource && !string.IsNullOrWhiteSpace(SourceVolumeSerial));
        BeginSourceRebindCommand = new RelayCommand(BeginSourceRebind, () => IsSourceLocked && !IsSourceRebindPanelOpen);
        UnlockSourceRebindCommand = new RelayCommand(UnlockSourceRebind, () => CanUnlockSourceRebind);
        CancelSourceRebindCommand = new RelayCommand(CancelSourceRebind, () => IsSourceRebindPanelOpen);

        SaveDestinationBindingCommand = new RelayCommand(SaveDestinationBinding, () => CanEditDestination && !string.IsNullOrWhiteSpace(DestinationVolumeSerial));
        BeginDestinationRebindCommand = new RelayCommand(BeginDestinationRebind, () => IsDestinationLocked && !IsDestinationRebindPanelOpen);
        UnlockDestinationRebindCommand = new RelayCommand(UnlockDestinationRebind, () => CanUnlockDestinationRebind);
        CancelDestinationRebindCommand = new RelayCommand(CancelDestinationRebind, () => IsDestinationRebindPanelOpen);

        LoadFromConfig();
        RefreshConnectedDrives();
    }

    public ObservableCollection<DiscoveredDriveItemViewModel> ConnectedDrives { get; } = [];

    public RelayCommand RefreshDrivesCommand { get; }
    public RelayCommand SaveSettingsCommand { get; }
    public RelayCommand ToggleDriveModeCommand { get; }

    public RelayCommand SaveSourceBindingCommand { get; }
    public RelayCommand BeginSourceRebindCommand { get; }
    public RelayCommand UnlockSourceRebindCommand { get; }
    public RelayCommand CancelSourceRebindCommand { get; }

    public RelayCommand SaveDestinationBindingCommand { get; }
    public RelayCommand BeginDestinationRebindCommand { get; }
    public RelayCommand UnlockDestinationRebindCommand { get; }
    public RelayCommand CancelDestinationRebindCommand { get; }

    public bool UseMockDrives
    {
        get => _useMockDrives;
        set
        {
            if (SetProperty(ref _useMockDrives, value))
            {
                OnPropertyChanged(nameof(DriveModeButtonText));
                OnPropertyChanged(nameof(UseHardwareDrives));
            }
        }
    }

    public bool UseHardwareDrives => !UseMockDrives;

    public string DriveModeButtonText => UseMockDrives
        ? "Mode: Mock Test Folders (Click to Switch to Real Drives)"
        : "Mode: Real Hardware Serial Binding (Click to Switch to Mock)";

    public bool AutoOpenOnDrivePlugIn
    {
        get => _autoOpenOnDrivePlugIn;
        set
        {
            if (SetProperty(ref _autoOpenOnDrivePlugIn, value))
            {
                _config.AutoOpenOnDrivePlugIn = value;
                _configService.Save(_config);
                StatusMessage = value
                    ? "Plug-in Auto-Open ENABLED: PeytonVault opens automatically when bound drives connect."
                    : "Plug-in Auto-Open DISABLED: PeytonVault stays in the tray/menu bar until you open it.";
            }
        }
    }

    public string SourceVolumeSerial
    {
        get => _sourceVolumeSerial;
        set
        {
            if (SetProperty(ref _sourceVolumeSerial, value))
            {
                OnPropertyChanged(nameof(SourceSummaryText));
                SaveSourceBindingCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string DestinationVolumeSerial
    {
        get => _destinationVolumeSerial;
        set
        {
            if (SetProperty(ref _destinationVolumeSerial, value))
            {
                OnPropertyChanged(nameof(DestinationSummaryText));
                SaveDestinationBindingCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsSourceBound => !string.IsNullOrWhiteSpace(_config.SourceVolumeSerial);
    public bool IsSourceLocked => IsSourceBound && !_isSourceRebindUnlocked;
    public bool CanEditSource => !IsSourceLocked;

    public string SourceLockBadgeText => IsSourceLocked
        ? "LOCKED"
        : (_isSourceRebindUnlocked ? "REPLACEMENT UNLOCKED" : "SETUP REQUIRED");

    public string SourceSummaryText => IsSourceLocked
        ? $"Locked to bound travel drive: {_config.SourceVolumeSerial}"
        : (string.IsNullOrWhiteSpace(SourceVolumeSerial)
            ? "Unbound — plug in her portable travel drive and click 'Select Source' on the left."
            : $"Selected: '{SourceVolumeSerial}' (not saved yet — click Save & Lock Source Drive).");

    public bool IsSourceRebindPanelOpen
    {
        get => _isSourceRebindPanelOpen;
        private set
        {
            if (SetProperty(ref _isSourceRebindPanelOpen, value))
            {
                BeginSourceRebindCommand.RaiseCanExecuteChanged();
                UnlockSourceRebindCommand.RaiseCanExecuteChanged();
                CancelSourceRebindCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool ConfirmSourceReplacementChecked
    {
        get => _confirmSourceReplacementChecked;
        set
        {
            if (SetProperty(ref _confirmSourceReplacementChecked, value))
            {
                OnPropertyChanged(nameof(CanUnlockSourceRebind));
                UnlockSourceRebindCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SourceRebindConfirmText
    {
        get => _sourceRebindConfirmText;
        set
        {
            if (SetProperty(ref _sourceRebindConfirmText, value))
            {
                OnPropertyChanged(nameof(CanUnlockSourceRebind));
                UnlockSourceRebindCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool CanUnlockSourceRebind =>
        IsSourceRebindPanelOpen
        && ConfirmSourceReplacementChecked
        && string.Equals(SourceRebindConfirmText.Trim(), ReplacementConfirmPhrase, StringComparison.OrdinalIgnoreCase);

    public bool IsDestinationBound => !string.IsNullOrWhiteSpace(_config.DestinationVolumeSerial);
    public bool IsDestinationLocked => IsDestinationBound && !_isDestinationRebindUnlocked;
    public bool CanEditDestination => !IsDestinationLocked;

    public string DestinationLockBadgeText => IsDestinationLocked
        ? "LOCKED"
        : (_isDestinationRebindUnlocked ? "REPLACEMENT UNLOCKED" : "SETUP REQUIRED");

    public string DestinationSummaryText => IsDestinationLocked
        ? $"Locked to bound backup vault: {_config.DestinationVolumeSerial}"
        : (string.IsNullOrWhiteSpace(DestinationVolumeSerial)
            ? "Unbound — plug in the 4 TB backup drive and click 'Select Destination' on the left."
            : $"Selected: '{DestinationVolumeSerial}' (not saved yet — click Save & Lock Destination).");

    public bool IsDestinationRebindPanelOpen
    {
        get => _isDestinationRebindPanelOpen;
        private set
        {
            if (SetProperty(ref _isDestinationRebindPanelOpen, value))
            {
                BeginDestinationRebindCommand.RaiseCanExecuteChanged();
                UnlockDestinationRebindCommand.RaiseCanExecuteChanged();
                CancelDestinationRebindCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool ConfirmDestinationReplacementChecked
    {
        get => _confirmDestinationReplacementChecked;
        set
        {
            if (SetProperty(ref _confirmDestinationReplacementChecked, value))
            {
                OnPropertyChanged(nameof(CanUnlockDestinationRebind));
                UnlockDestinationRebindCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string DestinationRebindConfirmText
    {
        get => _destinationRebindConfirmText;
        set
        {
            if (SetProperty(ref _destinationRebindConfirmText, value))
            {
                OnPropertyChanged(nameof(CanUnlockDestinationRebind));
                UnlockDestinationRebindCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool CanUnlockDestinationRebind =>
        IsDestinationRebindPanelOpen
        && ConfirmDestinationReplacementChecked
        && string.Equals(DestinationRebindConfirmText.Trim(), ReplacementConfirmPhrase, StringComparison.OrdinalIgnoreCase);

    public string MockSourcePath
    {
        get => _mockSourcePath;
        set => SetProperty(ref _mockSourcePath, value);
    }

    public string MockDestinationPath
    {
        get => _mockDestinationPath;
        set => SetProperty(ref _mockDestinationPath, value);
    }

    public int ReminderIntervalDays
    {
        get => _reminderIntervalDays;
        set => SetProperty(ref _reminderIntervalDays, Math.Clamp(value, 1, 90));
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string SetupInstructions =>
        "FIRST-TIME SETUP (LOCKED ONCE SAVED):\n" +
        "1. Plug in her drive(s) and click 'Refresh Drives'.\n" +
        "2. Click 'Select Source' on her Portable Travel Drive, then click 'Save & Lock Source Drive'.\n" +
        "3. Click 'Select Destination' on her 4 TB Seagate Backup Drive (Windows Serial 0135-D589 / Mac Volume 'Expansion'), then click 'Save & Lock Destination Drive'.\n\n" +
        "REPLACING A DRIVE LATER (SAFETY INTERLOCK):\n" +
        "• Once a drive is saved, its slot locks so a stray click can never change where backups read or write.\n" +
        "• To switch to a replacement drive: click 'Replace Drive...', check the confirmation box, type CHANGE, unlock the slot, pick the new drive, and click Save & Lock.";

    public void LoadFromConfig()
    {
        UseMockDrives = _config.UseMockDrives;
        _autoOpenOnDrivePlugIn = _config.AutoOpenOnDrivePlugIn;
        OnPropertyChanged(nameof(AutoOpenOnDrivePlugIn));
        _sourceVolumeSerial = _config.SourceVolumeSerial ?? string.Empty;
        _destinationVolumeSerial = _config.DestinationVolumeSerial ?? string.Empty;
        MockSourcePath = _config.MockSourcePath;
        MockDestinationPath = _config.MockDestinationPath;
        ReminderIntervalDays = _config.ReminderIntervalDays;

        _isSourceRebindUnlocked = false;
        _isDestinationRebindUnlocked = false;
        ResetSourceRebindPrompt();
        ResetDestinationRebindPrompt();
        RaiseAllBindingNotifications();
    }

    public void RefreshConnectedDrives()
    {
        ConnectedDrives.Clear();
        foreach (var drive in DriveDiscoveryService.GetConnectedDrives())
        {
            ConnectedDrives.Add(new DiscoveredDriveItemViewModel(
                drive,
                SelectSourceCandidate,
                SelectDestinationCandidate,
                () => CanEditSource,
                () => CanEditDestination));
        }
    }

    private void SelectSourceCandidate(DiscoveredDrive drive)
    {
        if (!CanEditSource)
        {
            StatusMessage = "Source drive is locked. Complete the Replace Source interlock first.";
            return;
        }

        SourceVolumeSerial = drive.BindingIdentifier;
        StatusMessage = $"Source staged: {drive.VolumeLabel} ({drive.BindingIdentifier}). Click 'Save & Lock Source Drive' to commit.";
    }

    private void SelectDestinationCandidate(DiscoveredDrive drive)
    {
        if (!CanEditDestination)
        {
            StatusMessage = "Destination drive is locked. Complete the Replace Destination interlock first.";
            return;
        }

        DestinationVolumeSerial = drive.BindingIdentifier;
        StatusMessage = $"Destination staged: {drive.VolumeLabel} ({drive.BindingIdentifier}). Click 'Save & Lock Destination Drive' to commit.";
    }

    private void SaveSourceBinding()
    {
        if (!CanEditSource || string.IsNullOrWhiteSpace(SourceVolumeSerial))
        {
            return;
        }

        var normalized = SourceVolumeSerial.Trim();
        _config.SourceVolumeSerial = normalized;
        _config.UseMockDrives = false;
        UseMockDrives = false;
        _isSourceRebindUnlocked = false;
        ResetSourceRebindPrompt();

        PersistConfig($"SAVED & LOCKED Source Drive to '{normalized}'. Replacement now requires the safety interlock.");
        RaiseAllBindingNotifications();
    }

    private void SaveDestinationBinding()
    {
        if (!CanEditDestination || string.IsNullOrWhiteSpace(DestinationVolumeSerial))
        {
            return;
        }

        var normalized = DestinationVolumeSerial.Trim();
        _config.DestinationVolumeSerial = normalized;
        _config.UseMockDrives = false;
        UseMockDrives = false;
        _isDestinationRebindUnlocked = false;
        ResetDestinationRebindPrompt();

        PersistConfig($"SAVED & LOCKED Destination Drive to '{normalized}'. Replacement now requires the safety interlock.");
        RaiseAllBindingNotifications();
    }

    private void BeginSourceRebind()
    {
        if (!IsSourceLocked)
        {
            return;
        }

        _confirmSourceReplacementChecked = false;
        _sourceRebindConfirmText = string.Empty;
        OnPropertyChanged(nameof(ConfirmSourceReplacementChecked));
        OnPropertyChanged(nameof(SourceRebindConfirmText));
        OnPropertyChanged(nameof(CanUnlockSourceRebind));
        IsSourceRebindPanelOpen = true;
    }

    private void UnlockSourceRebind()
    {
        if (!CanUnlockSourceRebind)
        {
            return;
        }

        _isSourceRebindUnlocked = true;
        ResetSourceRebindPrompt();
        RaiseAllBindingNotifications();
        StatusMessage = "Source drive UNLOCKED for replacement. Select the new drive and click 'Save & Lock Source Drive'.";
    }

    private void CancelSourceRebind()
    {
        ResetSourceRebindPrompt();
        StatusMessage = "Source replacement cancelled — existing drive binding remains locked.";
    }

    private void BeginDestinationRebind()
    {
        if (!IsDestinationLocked)
        {
            return;
        }

        _confirmDestinationReplacementChecked = false;
        _destinationRebindConfirmText = string.Empty;
        OnPropertyChanged(nameof(ConfirmDestinationReplacementChecked));
        OnPropertyChanged(nameof(DestinationRebindConfirmText));
        OnPropertyChanged(nameof(CanUnlockDestinationRebind));
        IsDestinationRebindPanelOpen = true;
    }

    private void UnlockDestinationRebind()
    {
        if (!CanUnlockDestinationRebind)
        {
            return;
        }

        _isDestinationRebindUnlocked = true;
        ResetDestinationRebindPrompt();
        RaiseAllBindingNotifications();
        StatusMessage = "Destination drive UNLOCKED for replacement. Select the new drive and click 'Save & Lock Destination Drive'.";
    }

    private void CancelDestinationRebind()
    {
        ResetDestinationRebindPrompt();
        StatusMessage = "Destination replacement cancelled — existing drive binding remains locked.";
    }

    private void SaveGeneralSettings()
    {
        _config.UseMockDrives = UseMockDrives;

        if (CanEditSource && !string.IsNullOrWhiteSpace(SourceVolumeSerial))
        {
            _config.SourceVolumeSerial = SourceVolumeSerial.Trim();
            _isSourceRebindUnlocked = false;
            ResetSourceRebindPrompt();
        }

        if (CanEditDestination && !string.IsNullOrWhiteSpace(DestinationVolumeSerial))
        {
            _config.DestinationVolumeSerial = DestinationVolumeSerial.Trim();
            _isDestinationRebindUnlocked = false;
            ResetDestinationRebindPrompt();
        }

        if (!string.IsNullOrWhiteSpace(MockSourcePath))
        {
            _config.MockSourcePath = MockSourcePath.Trim();
        }

        if (!string.IsNullOrWhiteSpace(MockDestinationPath))
        {
            _config.MockDestinationPath = MockDestinationPath.Trim();
        }

        _config.ReminderIntervalDays = Math.Clamp(ReminderIntervalDays, 1, 90);

        if (_config.UseMockDrives)
        {
            Directory.CreateDirectory(_config.MockSourcePath);
            Directory.CreateDirectory(_config.MockDestinationPath);
        }

        PersistConfig(_config.UseMockDrives
            ? "Saved settings! Using Mock Test Folders."
            : $"Saved settings! Active hardware binding — SRC: '{_config.SourceVolumeSerial ?? "unset"}', DST: '{_config.DestinationVolumeSerial ?? "unset"}'.");

        RaiseAllBindingNotifications();
    }

    private void PersistConfig(string message)
    {
        _config.ReminderIntervalDays = Math.Clamp(ReminderIntervalDays, 1, 90);
        _config.AutoOpenOnDrivePlugIn = AutoOpenOnDrivePlugIn;
        _configService.Save(_config);
        _onSettingsSaved();
        StatusMessage = message;
    }

    private void ResetSourceRebindPrompt()
    {
        _confirmSourceReplacementChecked = false;
        _sourceRebindConfirmText = string.Empty;
        OnPropertyChanged(nameof(ConfirmSourceReplacementChecked));
        OnPropertyChanged(nameof(SourceRebindConfirmText));
        OnPropertyChanged(nameof(CanUnlockSourceRebind));
        IsSourceRebindPanelOpen = false;
    }

    private void ResetDestinationRebindPrompt()
    {
        _confirmDestinationReplacementChecked = false;
        _destinationRebindConfirmText = string.Empty;
        OnPropertyChanged(nameof(ConfirmDestinationReplacementChecked));
        OnPropertyChanged(nameof(DestinationRebindConfirmText));
        OnPropertyChanged(nameof(CanUnlockDestinationRebind));
        IsDestinationRebindPanelOpen = false;
    }

    private void RaiseAllBindingNotifications()
    {
        OnPropertyChanged(nameof(SourceVolumeSerial));
        OnPropertyChanged(nameof(DestinationVolumeSerial));
        OnPropertyChanged(nameof(IsSourceBound));
        OnPropertyChanged(nameof(IsSourceLocked));
        OnPropertyChanged(nameof(CanEditSource));
        OnPropertyChanged(nameof(SourceLockBadgeText));
        OnPropertyChanged(nameof(SourceSummaryText));
        OnPropertyChanged(nameof(IsDestinationBound));
        OnPropertyChanged(nameof(IsDestinationLocked));
        OnPropertyChanged(nameof(CanEditDestination));
        OnPropertyChanged(nameof(DestinationLockBadgeText));
        OnPropertyChanged(nameof(DestinationSummaryText));

        SaveSourceBindingCommand.RaiseCanExecuteChanged();
        BeginSourceRebindCommand.RaiseCanExecuteChanged();
        UnlockSourceRebindCommand.RaiseCanExecuteChanged();
        CancelSourceRebindCommand.RaiseCanExecuteChanged();

        SaveDestinationBindingCommand.RaiseCanExecuteChanged();
        BeginDestinationRebindCommand.RaiseCanExecuteChanged();
        UnlockDestinationRebindCommand.RaiseCanExecuteChanged();
        CancelDestinationRebindCommand.RaiseCanExecuteChanged();

        foreach (var item in ConnectedDrives)
        {
            item.RefreshCommandStates();
        }
    }
}
