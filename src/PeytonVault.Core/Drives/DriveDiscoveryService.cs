namespace PeytonVault.Core.Drives;

public sealed record DiscoveredDrive(
    string RootPath,
    string VolumeLabel,
    string BindingIdentifier,
    string FileSystem,
    string DriveKind,
    long TotalBytes,
    long FreeBytes,
    bool IsSystemDrive);

/// <summary>
/// Discovers connected physical/external volumes on Windows and macOS so users can bind
/// Source and Destination serials/names from the Settings screen without editing JSON manually.
/// </summary>
public static class DriveDiscoveryService
{
    public static IReadOnlyList<DiscoveredDrive> GetConnectedDrives(string? macVolumesRoot = "/Volumes")
    {
        if (OperatingSystem.IsMacOS())
        {
            return DiscoverMacVolumes(macVolumesRoot ?? "/Volumes");
        }

        if (OperatingSystem.IsWindows())
        {
            return DiscoverWindowsDrives();
        }

        return [];
    }

    private static List<DiscoveredDrive> DiscoverWindowsDrives()
    {
        var result = new List<DiscoveredDrive>();
        var systemRoot = Path.GetPathRoot(Environment.SystemDirectory);

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType is not (DriveType.Removable or DriveType.Fixed))
            {
                continue;
            }

            try
            {
                var serial = WindowsVolumeDriveProvider.TryGetVolumeSerial(drive.Name) ?? drive.VolumeLabel;
                var isSys = !string.IsNullOrWhiteSpace(systemRoot)
                    && string.Equals(drive.Name, systemRoot, StringComparison.OrdinalIgnoreCase);

                var label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Local Volume" : drive.VolumeLabel;
                var kind = isSys
                    ? "System Drive"
                    : (drive.DriveType == DriveType.Removable ? "Removable USB" : "External / Fixed");

                result.Add(new DiscoveredDrive(
                    RootPath: drive.Name,
                    VolumeLabel: label,
                    BindingIdentifier: serial,
                    FileSystem: drive.DriveFormat,
                    DriveKind: kind,
                    TotalBytes: drive.TotalSize,
                    FreeBytes: drive.AvailableFreeSpace,
                    IsSystemDrive: isSys));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return result
            .OrderBy(d => d.IsSystemDrive)
            .ThenBy(d => d.RootPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<DiscoveredDrive> DiscoverMacVolumes(string volumesRoot)
    {
        var result = new List<DiscoveredDrive>();
        if (!Directory.Exists(volumesRoot))
        {
            return result;
        }

        foreach (var dir in Directory.EnumerateDirectories(volumesRoot))
        {
            try
            {
                var name = Path.GetFileName(dir);
                var info = new DriveInfo(dir);
                var isSys = string.Equals(name, "Macintosh HD", StringComparison.OrdinalIgnoreCase)
                    || new DirectoryInfo(dir).LinkTarget == "/";

                result.Add(new DiscoveredDrive(
                    RootPath: dir,
                    VolumeLabel: name,
                    BindingIdentifier: name,
                    FileSystem: info.IsReady ? info.DriveFormat : "Unknown",
                    DriveKind: isSys ? "System Volume" : "External Volume",
                    TotalBytes: info.IsReady ? info.TotalSize : 0,
                    FreeBytes: info.IsReady ? info.AvailableFreeSpace : 0,
                    IsSystemDrive: isSys));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return result
            .OrderBy(d => d.IsSystemDrive)
            .ThenBy(d => d.VolumeLabel, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
