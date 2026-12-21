using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using PeytonVault.Core.Configuration;

namespace PeytonVault.Core.Drives;

/// <summary>
/// Hardware drive provider for Windows binding source and destination drives by volume serial number
/// (e.g., "0135-D589") via Win32 GetVolumeInformation, with safe USB volume locking &amp; ejection.
/// </summary>
public sealed class WindowsVolumeDriveProvider : IDriveProvider
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;

    private const uint FsctlLockVolume = 0x00090018;
    private const uint FsctlDismountVolume = 0x00090020;
    private const uint IoctlStorageMediaRemoval = 0x002D4804;
    private const uint IoctlStorageEjectMedia = 0x002D4808;

    private readonly VaultConfig _config;
    private bool _destinationEjected;

    public WindowsVolumeDriveProvider(VaultConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public string ProviderName => "Windows Volume Serial";

    public string? SourceRootPath => ResolveDriveRoot(_config.SourceVolumeSerial);

    public string? DestinationRootPath =>
        _destinationEjected ? null : ResolveDriveRoot(_config.DestinationVolumeSerial);

    public bool IsSourceConnected =>
        !string.IsNullOrWhiteSpace(SourceRootPath) && Directory.Exists(SourceRootPath);

    public bool IsDestinationConnected =>
        !_destinationEjected && !string.IsNullOrWhiteSpace(DestinationRootPath) && Directory.Exists(DestinationRootPath);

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
        var root = DestinationRootPath;
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            return false;
        }

        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var ejected = TryEjectViaDeviceIoControl(root) || TryEjectViaShellVerb(root);
        if (ejected)
        {
            _destinationEjected = true;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        return ejected;
    }

    public void Refresh()
    {
        _destinationEjected = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public static string? TryGetVolumeSerial(string rootPath)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(rootPath))
        {
            return null;
        }

        var normalizedRoot = rootPath.EndsWith('\\') ? rootPath : rootPath + "\\";
        var volumeName = new StringBuilder(261);
        var fsName = new StringBuilder(261);

        if (!GetVolumeInformationW(
                normalizedRoot,
                volumeName,
                volumeName.Capacity,
                out var serialNumber,
                out _,
                out _,
                fsName,
                fsName.Capacity))
        {
            return null;
        }

        var high = (serialNumber >> 16) & 0xFFFF;
        var low = serialNumber & 0xFFFF;
        return $"{high:X4}-{low:X4}";
    }

    private static string? ResolveDriveRoot(string? targetIdentifier)
    {
        if (string.IsNullOrWhiteSpace(targetIdentifier))
        {
            return null;
        }

        var trimmed = targetIdentifier.Trim();

        // Allow explicit local directory override if a rooted folder path was entered
        if (trimmed.Contains(Path.DirectorySeparatorChar) && Path.IsPathRooted(trimmed) && Directory.Exists(trimmed))
        {
            return trimmed;
        }

        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var normalizedTargetSerial = NormalizeSerial(trimmed);

        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady)
                {
                    continue;
                }

                var serial = TryGetVolumeSerial(drive.Name);
                if (!string.IsNullOrEmpty(serial)
                    && string.Equals(NormalizeSerial(serial), normalizedTargetSerial, StringComparison.OrdinalIgnoreCase))
                {
                    return drive.Name;
                }
            }

            // Fallback: allow matching exact VolumeLabel (e.g. "PeytonVault") if serial wasn't used
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(drive.VolumeLabel)
                    && string.Equals(drive.VolumeLabel, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return drive.Name;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return null;
    }

    private static string NormalizeSerial(string value) =>
        value.Replace("-", string.Empty, StringComparison.Ordinal).Trim();

    private static bool TryEjectViaDeviceIoControl(string rootPath)
    {
        var driveLetter = rootPath.TrimEnd('\\');
        if (driveLetter.Length != 2 || driveLetter[1] != ':')
        {
            return false;
        }

        var devicePath = @"\\.\" + driveLetter;
        using var handle = CreateFileW(
            devicePath,
            GenericRead | GenericWrite,
            FileShareRead | FileShareWrite,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);

        if (handle.IsInvalid)
        {
            return false;
        }

        if (!DeviceIoControl(handle, FsctlLockVolume, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero))
        {
            return false;
        }

        _ = DeviceIoControl(handle, FsctlDismountVolume, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);

        // Allow media removal (PREVENT_MEDIA_REMOVAL = 0)
        var preventFlag = Marshal.AllocHGlobal(1);
        try
        {
            Marshal.WriteByte(preventFlag, 0);
            _ = DeviceIoControl(handle, IoctlStorageMediaRemoval, preventFlag, 1, IntPtr.Zero, 0, out _, IntPtr.Zero);
        }
        finally
        {
            Marshal.FreeHGlobal(preventFlag);
        }

        return DeviceIoControl(handle, IoctlStorageEjectMedia, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
    }

    private static bool TryEjectViaShellVerb(string rootPath)
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null)
            {
                return false;
            }

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell is null)
            {
                return false;
            }

            dynamic? myComputer = shell.Namespace(17);
            dynamic? driveItem = myComputer?.ParseName(rootPath.TrimEnd('\\'));
            if (driveItem is null)
            {
                return false;
            }

            driveItem.InvokeVerb("Eject");
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeInformationW(
        string lpRootPathName,
        StringBuilder lpVolumeNameBuffer,
        int nVolumeNameSize,
        out uint lpVolumeSerialNumber,
        out uint lpMaximumComponentLength,
        out uint lpFileSystemFlags,
        StringBuilder lpFileSystemNameBuffer,
        int nFileSystemNameSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        IntPtr lpInBuffer,
        uint nInBufferSize,
        IntPtr lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);
}
