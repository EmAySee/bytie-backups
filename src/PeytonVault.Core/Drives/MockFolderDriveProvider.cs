using PeytonVault.Core.Configuration;

namespace PeytonVault.Core.Drives;

/// <summary>
/// Folder-backed drive provider for development and testing without physical external drives.
/// </summary>
public sealed class MockFolderDriveProvider : IDriveProvider
{
    private readonly VaultConfig _config;
    private bool _sourceSimulatedConnected = true;
    private bool _destinationSimulatedConnected = true;

    public MockFolderDriveProvider(VaultConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));

        if (_config.UseMockDrives)
        {
            if (!string.IsNullOrWhiteSpace(_config.MockSourcePath))
            {
                Directory.CreateDirectory(_config.MockSourcePath);
            }

            if (!string.IsNullOrWhiteSpace(_config.MockDestinationPath))
            {
                Directory.CreateDirectory(_config.MockDestinationPath);
            }
        }
    }

    public string ProviderName => "Mock Folders";

    public string? SourceRootPath =>
        string.IsNullOrWhiteSpace(_config.MockSourcePath) ? null : _config.MockSourcePath;

    public string? DestinationRootPath =>
        string.IsNullOrWhiteSpace(_config.MockDestinationPath) ? null : _config.MockDestinationPath;

    public bool IsSourceConnected =>
        _sourceSimulatedConnected
        && !string.IsNullOrWhiteSpace(SourceRootPath)
        && Directory.Exists(SourceRootPath);

    public bool IsDestinationConnected =>
        _destinationSimulatedConnected
        && !string.IsNullOrWhiteSpace(DestinationRootPath)
        && Directory.Exists(DestinationRootPath);

    public bool IsAnyDisconnected => !IsSourceConnected || !IsDestinationConnected;

    public long DestinationFreeBytes
    {
        get
        {
            if (!IsDestinationConnected || string.IsNullOrWhiteSpace(DestinationRootPath))
            {
                return 0;
            }

            try
            {
                var fullPath = Path.GetFullPath(DestinationRootPath);
                var root = Path.GetPathRoot(fullPath);
                if (string.IsNullOrWhiteSpace(root))
                {
                    return 0;
                }

                var drive = new DriveInfo(root);
                return drive.IsReady ? drive.AvailableFreeSpace : 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return 0;
            }
        }
    }

    public event EventHandler? StateChanged;

    public bool EjectDestination()
    {
        if (!IsDestinationConnected)
        {
            return false;
        }

        _destinationSimulatedConnected = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void SetSimulatedConnection(bool sourceConnected, bool destinationConnected)
    {
        if (_sourceSimulatedConnected == sourceConnected && _destinationSimulatedConnected == destinationConnected)
        {
            return;
        }

        _sourceSimulatedConnected = sourceConnected;
        _destinationSimulatedConnected = destinationConnected;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Toggles between connected (both online) and disconnected (both offline) for UI simulation.
    /// If either drive was disconnected or ejected, calling toggle reconnects both.
    /// </summary>
    public void ToggleSimulatedConnection()
    {
        if (_sourceSimulatedConnected && _destinationSimulatedConnected)
        {
            SetSimulatedConnection(false, false);
        }
        else
        {
            SetSimulatedConnection(true, true);
        }
    }
}
