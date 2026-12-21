using PeytonVault.Core.Configuration;

namespace PeytonVault.Core.Drives;

/// <summary>
/// Selects the active <see cref="IDriveProvider"/> based on configuration without leaking provider details to callers.
/// </summary>
public static class DriveProviderFactory
{
    public static IDriveProvider Create(VaultConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (config.UseMockDrives)
        {
            return new MockFolderDriveProvider(config);
        }

        return OperatingSystem.IsMacOS()
            ? new MacVolumeDriveProvider(config)
            : new WindowsVolumeDriveProvider(config);
    }
}
