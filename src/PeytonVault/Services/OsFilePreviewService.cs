using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PeytonVault.Services;

public enum FilePreviewKind
{
    None,
    Image,
    Text,
    OsPreviewHandler,
    OsThumbnail,
    Unsupported
}

public sealed record FilePreviewLoadResult(
    FilePreviewKind Kind,
    ImageSource? Image = null,
    string? TextContent = null,
    Guid PreviewHandlerClsid = default,
    string StatusNote = "");

/// <summary>
/// Resolves file previews using WIC image decoding, UTF-8 text snippets, Windows Registry IPreviewHandler
/// COM handlers (for PDF/Office/SVG/installed OS extensions), and IShellItemImageFactory shell thumbnails.
/// </summary>
public static partial class OsFilePreviewService
{
    private const string PreviewHandlerInterfaceGuid = "{8895b1c6-b41f-4c1c-a562-0d564250836f}";
    private const int MaxTextPreviewBytes = 32 * 1024;

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".ico", ".tif", ".tiff", ".wdp", ".hdp"
    };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".markdown", ".json", ".xml", ".csv", ".tsv", ".log", ".cs", ".xaml", ".axaml",
        ".csproj", ".slnx", ".py", ".js", ".ts", ".tsx", ".jsx", ".html", ".htm", ".css", ".scss",
        ".ini", ".cfg", ".conf", ".yaml", ".yml", ".toml", ".ps1", ".sh", ".bat", ".cmd", ".sql",
        ".gitignore", ".editorconfig", ".svg"
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct SizeStruct
    {
        public int cx;
        public int cy;
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SizeStruct size, int flags, out IntPtr phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(
        string pszPath,
        IntPtr pbc,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? ppv);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    public static Task<FilePreviewLoadResult> LoadPreviewAsync(string? filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return Task.FromResult(new FilePreviewLoadResult(FilePreviewKind.None));
        }

        return Task.Run(() => LoadPreviewCore(filePath, cancellationToken), cancellationToken);
    }

    private static FilePreviewLoadResult LoadPreviewCore(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ext = Path.GetExtension(filePath);

        // 1. Direct WIC image preview (supports standard formats + OS-installed WIC codecs cleanly)
        if (ImageExtensions.Contains(ext))
        {
            var img = TryLoadWicImage(filePath);
            if (img is not null)
            {
                return new FilePreviewLoadResult(
                    FilePreviewKind.Image,
                    Image: img,
                    StatusNote: $"Image preview ({img.PixelWidth}x{img.PixelHeight})");
            }
        }

        // 2. Installed Windows OS Preview Handler (PDF, Office, SVG, PowerToys, etc.)
        // Check OS preview handlers before raw text fallback for markup/docs like .svg/.html/.md if desired,
        // while keeping plain text extensions fast and CRT-themed when no handler is preferred.
        var handlerClsid = FindPreviewHandlerClsid(ext);
        if (handlerClsid != Guid.Empty && !IsPlainTextPreferred(ext))
        {
            return new FilePreviewLoadResult(
                FilePreviewKind.OsPreviewHandler,
                PreviewHandlerClsid: handlerClsid,
                StatusNote: $"OS Preview Handler ({ext.ToUpperInvariant()})");
        }

        // 3. Text / code preview
        if (TextExtensions.Contains(ext))
        {
            var text = TryLoadTextSnippet(filePath);
            if (text is not null)
            {
                return new FilePreviewLoadResult(
                    FilePreviewKind.Text,
                    TextContent: text,
                    StatusNote: $"Text preview ({ext.ToUpperInvariant()})");
            }
        }

        if (handlerClsid != Guid.Empty)
        {
            return new FilePreviewLoadResult(
                FilePreviewKind.OsPreviewHandler,
                PreviewHandlerClsid: handlerClsid,
                StatusNote: $"OS Preview Handler ({ext.ToUpperInvariant()})");
        }

        // 4. Windows Shell high-resolution thumbnail (videos, HEIC, WEBP, PDFs without preview handler, RAW, PSD, etc.)
        var shellThumb = TryGetShellThumbnail(filePath, 640);
        if (shellThumb is not null)
        {
            return new FilePreviewLoadResult(
                FilePreviewKind.OsThumbnail,
                Image: shellThumb,
                StatusNote: $"OS Shell Thumbnail ({(string.IsNullOrWhiteSpace(ext) ? "file" : ext.ToUpperInvariant())})");
        }

        return new FilePreviewLoadResult(
            FilePreviewKind.Unsupported,
            StatusNote: $"No preview handler installed for '{(string.IsNullOrWhiteSpace(ext) ? "this file" : ext)}'. Click 'View File' to open in its app.");
    }

    public static BitmapSource? TryGetShellThumbnail(string filePath, int maxSize = 640)
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(filePath))
        {
            return null;
        }

        IntPtr hBitmap = IntPtr.Zero;
        IShellItemImageFactory? factory = null;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            var hr = SHCreateItemFromParsingName(filePath, IntPtr.Zero, ref iid, out factory);
            if (hr != 0 || factory is null)
            {
                return null;
            }

            // SIIGBF_BIGGERSIZEOK (0x01) | SIIGBF_THUMBNAILONLY (0x08) avoids generic file icons when no codec exists.
            const int SiigbfBiggerSizeOk = 0x01;
            const int SiigbfThumbnailOnly = 0x08;
            var hrImg = factory.GetImage(new SizeStruct { cx = maxSize, cy = maxSize }, SiigbfBiggerSizeOk | SiigbfThumbnailOnly, out hBitmap);
            if (hrImg != 0 || hBitmap == IntPtr.Zero)
            {
                return null;
            }

            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                DeleteObject(hBitmap);
            }

            if (factory is not null && Marshal.IsComObject(factory))
            {
                Marshal.ReleaseComObject(factory);
            }
        }
    }

    public static Guid FindPreviewHandlerClsid(string extension)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(extension))
        {
            return Guid.Empty;
        }

        if (!extension.StartsWith('.'))
        {
            extension = "." + extension;
        }

        try
        {
            var direct = ReadClsidFromShellEx(Registry.ClassesRoot, $@"{extension}\ShellEx\{PreviewHandlerInterfaceGuid}");
            if (direct != Guid.Empty)
            {
                return direct;
            }

            using (var extKey = Registry.ClassesRoot.OpenSubKey(extension))
            {
                if (extKey?.GetValue(null) is string progId && !string.IsNullOrWhiteSpace(progId))
                {
                    var progIdClsid = ReadClsidFromShellEx(Registry.ClassesRoot, $@"{progId}\ShellEx\{PreviewHandlerInterfaceGuid}");
                    if (progIdClsid != Guid.Empty)
                    {
                        return progIdClsid;
                    }
                }
            }

            var sysAssoc = ReadClsidFromShellEx(
                Registry.ClassesRoot,
                $@"SystemFileAssociations\{extension}\ShellEx\{PreviewHandlerInterfaceGuid}");
            if (sysAssoc != Guid.Empty)
            {
                return sysAssoc;
            }
        }
        catch
        {
            // Ignore restricted registry lookups cleanly.
        }

        return Guid.Empty;
    }

    private static bool IsPlainTextPreferred(string ext) =>
        ext.Equals(".txt", StringComparison.OrdinalIgnoreCase)
        || ext.Equals(".md", StringComparison.OrdinalIgnoreCase)
        || ext.Equals(".json", StringComparison.OrdinalIgnoreCase)
        || ext.Equals(".log", StringComparison.OrdinalIgnoreCase)
        || ext.Equals(".csv", StringComparison.OrdinalIgnoreCase);

    private static Guid ReadClsidFromShellEx(RegistryKey root, string subKeyPath)
    {
        using var key = root.OpenSubKey(subKeyPath);
        if (key?.GetValue(null) is string rawGuid && Guid.TryParse(rawGuid.Trim(), out var parsed))
        {
            return parsed;
        }

        return Guid.Empty;
    }

    private static BitmapImage? TryLoadWicImage(string filePath)
    {
        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 1000;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryLoadTextSnippet(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var length = (int)Math.Min(fs.Length, MaxTextPreviewBytes);
            var buffer = new byte[length];
            var totalRead = 0;
            while (totalRead < length)
            {
                var read = fs.Read(buffer, totalRead, length - totalRead);
                if (read == 0)
                {
                    break;
                }

                totalRead += read;
            }

            var content = Encoding.UTF8.GetString(buffer, 0, totalRead);
            if (fs.Length > MaxTextPreviewBytes)
            {
                content += Environment.NewLine + Environment.NewLine + "[Preview truncated at 32 KB — click 'View File' to open the full file.]";
            }

            return content;
        }
        catch
        {
            return null;
        }
    }
}
