using System.Windows.Forms;
using System.Windows.Threading;

namespace PeytonVault.Services;

/// <summary>
/// Zero-polling Windows USB/volume arrival and removal listener via WM_DEVICECHANGE.
/// Runs on an invisible tool window so it still wakes PeytonVault when minimized or started in tray.
/// </summary>
public sealed class DriveArrivalMonitor : NativeWindow, IDisposable
{
    private const int WmDeviceChange = 0x0219;
    private const int DbtDeviceArrival = 0x8000;
    private const int DbtDeviceRemoveComplete = 0x8004;
    private const int WsExToolWindow = 0x00000080;

    private readonly Action<bool> _onTopologyChanged;
    private readonly DispatcherTimer _debounceTimer;
    private bool _pendingArrival;
    private bool _disposed;

    public DriveArrivalMonitor(Action<bool> onTopologyChanged, Dispatcher dispatcher)
    {
        _onTopologyChanged = onTopologyChanged ?? throw new ArgumentNullException(nameof(onTopologyChanged));
        ArgumentNullException.ThrowIfNull(dispatcher);

        _debounceTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _debounceTimer.Tick += OnDebounceTick;

        CreateHandle(new CreateParams
        {
            ExStyle = WsExToolWindow
        });
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmDeviceChange)
        {
            var code = m.WParam.ToInt32();
            if (code == DbtDeviceArrival)
            {
                ScheduleNotification(isArrival: true);
            }
            else if (code == DbtDeviceRemoveComplete)
            {
                ScheduleNotification(isArrival: false);
            }
        }

        base.WndProc(ref m);
    }

    private void ScheduleNotification(bool isArrival)
    {
        if (_disposed)
        {
            return;
        }

        // Preserve arrival flag if multiple device nodes settle within the debounce window.
        _pendingArrival |= isArrival;
        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void OnDebounceTick(object? sender, EventArgs e)
    {
        _debounceTimer.Stop();
        if (_disposed)
        {
            return;
        }

        var isArrival = _pendingArrival;
        _pendingArrival = false;
        _onTopologyChanged(isArrival);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debounceTimer.Stop();
        _debounceTimer.Tick -= OnDebounceTick;

        if (Handle != IntPtr.Zero)
        {
            DestroyHandle();
        }
    }
}
