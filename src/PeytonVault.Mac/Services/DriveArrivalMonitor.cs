using Avalonia.Threading;

namespace PeytonVault.Mac.Services;

/// <summary>
/// Watches macOS /Volumes for USB drive mounts and unmounts with zero disk polling.
/// Safe no-op when run off macOS (e.g., Windows design/smoke builds).
/// </summary>
public sealed class DriveArrivalMonitor : IDisposable
{
    private readonly Action<bool> _onTopologyChanged;
    private readonly FileSystemWatcher? _watcher;
    private readonly Timer? _debounceTimer;
    private int _pendingArrival;
    private bool _disposed;

    public DriveArrivalMonitor(Action<bool> onTopologyChanged, string volumesRoot = "/Volumes")
    {
        _onTopologyChanged = onTopologyChanged ?? throw new ArgumentNullException(nameof(onTopologyChanged));

        if (!OperatingSystem.IsMacOS() || !Directory.Exists(volumesRoot))
        {
            return;
        }

        try
        {
            _debounceTimer = new Timer(OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);
            _watcher = new FileSystemWatcher(volumesRoot)
            {
                NotifyFilter = NotifyFilters.DirectoryName,
                IncludeSubdirectories = false,
                EnableRaisingEvents = true
            };
            _watcher.Created += OnVolumeCreated;
            _watcher.Deleted += OnVolumeDeleted;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            _watcher?.Dispose();
            _watcher = null;
            _debounceTimer?.Dispose();
            _debounceTimer = null;
        }
    }

    private void OnVolumeCreated(object sender, FileSystemEventArgs e)
    {
        Interlocked.Exchange(ref _pendingArrival, 1);
        _debounceTimer?.Change(400, Timeout.Infinite);
    }

    private void OnVolumeDeleted(object sender, FileSystemEventArgs e)
    {
        _debounceTimer?.Change(400, Timeout.Infinite);
    }

    private void OnDebounceElapsed(object? state)
    {
        if (_disposed)
        {
            return;
        }

        var isArrival = Interlocked.Exchange(ref _pendingArrival, 0) == 1;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed)
            {
                _onTopologyChanged(isArrival);
            }
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Created -= OnVolumeCreated;
            _watcher.Deleted -= OnVolumeDeleted;
            _watcher.Dispose();
        }

        _debounceTimer?.Dispose();
    }
}
