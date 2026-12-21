using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PeytonVault.Controls;

/// <summary>
/// Hosts an OS-registered COM IPreviewHandler (e.g., PDF, Office, PowerToys handlers)
/// inside a child HWND, deterministically unloading and releasing COM objects/streams on file change or hide.
/// </summary>
public sealed class OsPreviewHandlerHost : HwndHost
{
    private const int WsChild = 0x40000000;
    private const int WsVisible = 0x10000000;
    private const int WsClipChildren = 0x02000000;
    private const uint ClsctxServer = 0x1 | 0x4; // INPROC_SERVER | LOCAL_SERVER
    private const uint StgmReadShareDenyNone = 0x00000040; // STGM_READ (0) | STGM_SHARE_DENY_NONE (0x40)

    private IntPtr _hwndHost;
    private object? _currentHandler;
    private IStream? _currentStream;
    private object? _currentShellItem;

    public event EventHandler<string>? PreviewFailed;

    [StructLayout(LayoutKind.Sequential)]
    private struct RectStruct
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [ComImport]
    [Guid("8895b1c6-b41f-4c1c-a562-0d564250836f")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPreviewHandler
    {
        [PreserveSig] int SetWindow(IntPtr hwnd, ref RectStruct prc);
        [PreserveSig] int SetRect(ref RectStruct prc);
        [PreserveSig] int DoPreview();
        [PreserveSig] int Unload();
        [PreserveSig] int SetFocus();
        [PreserveSig] int QueryFocus(out IntPtr phwnd);
        [PreserveSig] int TranslateAccelerator(IntPtr pmsg);
    }

    [ComImport]
    [Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IInitializeWithStream
    {
        [PreserveSig] int Initialize(IStream pstream, uint grfMode);
    }

    [ComImport]
    [Guid("b7d14566-0509-4cce-a71f-0a554233bd9b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IInitializeWithFile
    {
        [PreserveSig] int Initialize([MarshalAs(UnmanagedType.LPWStr)] string pszFilePath, uint grfMode);
    }

    [ComImport]
    [Guid("7f73be3f-fb79-493c-a6c7-7ee14e245841")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IInitializeWithItem
    {
        [PreserveSig] int Initialize([MarshalAs(UnmanagedType.IUnknown)] object psi, uint grfMode);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(
        int dwExStyle,
        string lpszClassName,
        string lpszWindowName,
        int style,
        int x,
        int y,
        int width,
        int height,
        IntPtr hwndParent,
        IntPtr hMenu,
        IntPtr hInst,
        IntPtr pvParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(
        ref Guid rclsid,
        IntPtr pUnkOuter,
        uint dwClsContext,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out object? ppv);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateStreamOnFileEx(
        string pszFile,
        uint grfMode,
        uint dwAttributes,
        bool fCreate,
        IntPtr pstmTemplate,
        out IStream? ppstm);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(
        string pszPath,
        IntPtr pbc,
        ref Guid riid,
        [MarshalAs(UnmanagedType.IUnknown)] out object? ppv);

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        _hwndHost = CreateWindowExW(
            0,
            "STATIC",
            string.Empty,
            WsChild | WsVisible | WsClipChildren,
            0,
            0,
            Math.Max(1, (int)ActualWidth),
            Math.Max(1, (int)ActualHeight),
            hwndParent.Handle,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        return new HandleRef(this, _hwndHost);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        UnloadPreview();
        if (hwnd.Handle != IntPtr.Zero)
        {
            DestroyWindow(hwnd.Handle);
        }

        _hwndHost = IntPtr.Zero;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        UpdateHandlerRect();
    }

    public bool LoadPreview(string filePath, Guid clsid)
    {
        UnloadPreview();

        if (!OperatingSystem.IsWindows() || _hwndHost == IntPtr.Zero || clsid == Guid.Empty || !File.Exists(filePath))
        {
            return false;
        }

        try
        {
            var iidPreview = typeof(IPreviewHandler).GUID;
            var hrCreate = CoCreateInstance(ref clsid, IntPtr.Zero, ClsctxServer, ref iidPreview, out var handlerObj);
            if (hrCreate != 0 || handlerObj is not IPreviewHandler handler)
            {
                PreviewFailed?.Invoke(this, filePath);
                return false;
            }

            _currentHandler = handlerObj;

            var initialized = false;
            if (handlerObj is IInitializeWithStream initStream)
            {
                var hrStream = SHCreateStreamOnFileEx(filePath, StgmReadShareDenyNone, 0, false, IntPtr.Zero, out var stream);
                if (hrStream == 0 && stream is not null)
                {
                    _currentStream = stream;
                    initialized = initStream.Initialize(stream, 0) == 0;
                }
            }

            if (!initialized && handlerObj is IInitializeWithFile initFile)
            {
                initialized = initFile.Initialize(filePath, 0) == 0;
            }

            if (!initialized && handlerObj is IInitializeWithItem initItem)
            {
                var iidShellItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); // IShellItem
                var hrItem = SHCreateItemFromParsingName(filePath, IntPtr.Zero, ref iidShellItem, out var shellItem);
                if (hrItem == 0 && shellItem is not null)
                {
                    _currentShellItem = shellItem;
                    initialized = initItem.Initialize(shellItem, 0) == 0;
                }
            }

            if (!initialized)
            {
                UnloadPreview();
                PreviewFailed?.Invoke(this, filePath);
                return false;
            }

            var rect = GetScaledClientRect();
            handler.SetWindow(_hwndHost, ref rect);
            handler.SetRect(ref rect);

            var hrPreview = handler.DoPreview();
            if (hrPreview != 0)
            {
                UnloadPreview();
                PreviewFailed?.Invoke(this, filePath);
                return false;
            }

            return true;
        }
        catch
        {
            UnloadPreview();
            PreviewFailed?.Invoke(this, filePath);
            return false;
        }
    }

    public void UnloadPreview()
    {
        if (_currentHandler is IPreviewHandler handler)
        {
            try
            {
                handler.Unload();
            }
            catch
            {
                // Best-effort COM handler teardown.
            }
        }

        if (_currentHandler is not null && Marshal.IsComObject(_currentHandler))
        {
            try
            {
                Marshal.ReleaseComObject(_currentHandler);
            }
            catch
            {
            }
        }

        if (_currentStream is not null && Marshal.IsComObject(_currentStream))
        {
            try
            {
                Marshal.ReleaseComObject(_currentStream);
            }
            catch
            {
            }
        }

        if (_currentShellItem is not null && Marshal.IsComObject(_currentShellItem))
        {
            try
            {
                Marshal.ReleaseComObject(_currentShellItem);
            }
            catch
            {
            }
        }

        _currentHandler = null;
        _currentStream = null;
        _currentShellItem = null;
    }

    private void UpdateHandlerRect()
    {
        if (_currentHandler is IPreviewHandler handler && _hwndHost != IntPtr.Zero)
        {
            try
            {
                var rect = GetScaledClientRect();
                handler.SetRect(ref rect);
            }
            catch
            {
            }
        }
    }

    private RectStruct GetScaledClientRect()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var width = Math.Max(1, (int)Math.Round(ActualWidth * dpi.DpiScaleX));
        var height = Math.Max(1, (int)Math.Round(ActualHeight * dpi.DpiScaleY));
        return new RectStruct
        {
            Left = 0,
            Top = 0,
            Right = width,
            Bottom = height
        };
    }
}
