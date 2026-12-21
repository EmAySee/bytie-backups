using System.Diagnostics;
using PeytonVault.Core.Configuration;

namespace PeytonVault.Core.Drives;

/// <summary>
/// macOS drive provider resolving local user source folders and mounted /Volumes/&lt;Name&gt; backup targets,
/// with native `diskutil eject` support.
/// </summary>
public sealed class MacVolumeDriveProvider : IDriveProvider
{
    private readonly VaultConfig _config;
    private readonly string _volumesRoot;
    private bool _ejectedUntilRefresh;

    public MacVolumeDriveProvider(VaultConfig config, string volumesRoot = "/Volumes")
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _volumesRoot = string.IsNullOrWhiteSpace(volumesRoot) ? "/Volumes" : volumesRoot;
    }

    public string ProviderName => "macOS Volume";

    public string? SourceRootPath
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_config.MacSourcePath))
            {
                return _config.MacSourcePath;
            }

            if (!string.IsNullOrWhiteSpace(_config.SourceVolumeSerial))
            {
                return ResolveVolumeByNameOrId(_config.SourceVolumeSerial);
            }

            var homeDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return string.IsNullOrWhiteSpace(homeDocs) ? null : homeDocs;
        }
    }

    public string? DestinationRootPath =>
        _ejectedUntilRefresh ? null : ResolveVolumeByNameOrId(_config.DestinationVolumeSerial);

    public bool IsSourceConnected =>
        !string.IsNullOrWhiteSpace(SourceRootPath) && Directory.Exists(SourceRootPath);

    public bool IsDestinationConnected =>
        !_ejectedUntilRefresh && !string.IsNullOrWhiteSpace(DestinationRootPath) && Directory.Exists(DestinationRootPath);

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
                var drive = new DriveInfo(DestinationRootPath);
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
        var mountPath = DestinationRootPath;
        if (string.IsNullOrWhiteSpace(mountPath) || !Directory.Exists(mountPath))
        {
            return false;
        }

        if (!OperatingSystem.IsMacOS())
        {
            _ejectedUntilRefresh = true;
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "diskutil",
                Arguments = $"eject \"{mountPath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });

            if (proc is null)
            {
                return false;
            }

            proc.WaitForExit(10_000);
            if (proc.ExitCode == 0)
            {
                _ejectedUntilRefresh = true;
                StateChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }

            return false;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public void Refresh()
    {
        _ejectedUntilRefresh = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private string? ResolveVolumeByNameOrId(string? volumeIdentifier)
    {
        if (string.IsNullOrWhiteSpace(volumeIdentifier) || !Directory.Exists(_volumesRoot))
        {
            return null;
        }

        // Direct path or /Volumes/<VolumeName> match
        if (Path.IsPathRooted(volumeIdentifier) && Directory.Exists(volumeIdentifier))
        {
            return volumeIdentifier;
        }

        var directMount = Path.Combine(_volumesRoot, volumeIdentifier);
        if (Directory.Exists(directMount))
        {
            return directMount;
        }

        // Fallback: match volume UUID via `diskutil info` on macOS when DestinationVolumeSerial stores a UUID
        if (!OperatingSystem.IsMacOS())
        {
            return null;
        }

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(_volumesRoot))
            {
                if (VolumeMatchesUuid(dir, volumeIdentifier))
                {
                    return dir;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return null;
    }

    private static bool VolumeMatchesUuid(string mountPath, string expectedUuid)
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "diskutil",
                Arguments = $"info \"{mountPath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });

            if (proc is null)
            {
                return false;
            }

            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(3_000);
            return output.Contains(expectedUuid, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
