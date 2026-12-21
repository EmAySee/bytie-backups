using System.Diagnostics;
using System.Text;
using Avalonia.Media.Imaging;

namespace PeytonVault.Mac.Services;

public enum FilePreviewKind
{
    None,
    Image,
    Text,
    QuickLookThumbnail,
    Unsupported
}

public sealed record FilePreviewLoadResult(
    FilePreviewKind Kind,
    Bitmap? Image = null,
    string? TextContent = null,
    string StatusNote = "");

/// <summary>
/// Resolves previews on macOS using native Avalonia bitmap decoding, UTF-8 text snippets,
/// and macOS QuickLook thumbnails (qlmanage -t) for PDF/Office/HEIC/video/installed generators.
/// </summary>
public static class OsFilePreviewService
{
    private const int MaxTextPreviewBytes = 32 * 1024;

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".ico"
    };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".markdown", ".json", ".xml", ".csv", ".tsv", ".log", ".cs", ".xaml", ".axaml",
        ".csproj", ".slnx", ".py", ".js", ".ts", ".tsx", ".jsx", ".html", ".htm", ".css", ".scss",
        ".ini", ".cfg", ".conf", ".yaml", ".yml", ".toml", ".ps1", ".sh", ".bat", ".cmd", ".sql",
        ".gitignore", ".editorconfig", ".svg"
    };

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

        if (ImageExtensions.Contains(ext))
        {
            var bmp = TryLoadBitmap(filePath);
            if (bmp is not null)
            {
                return new FilePreviewLoadResult(
                    FilePreviewKind.Image,
                    Image: bmp,
                    StatusNote: $"Image preview ({bmp.PixelSize.Width}x{bmp.PixelSize.Height})");
            }
        }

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

        if (OperatingSystem.IsMacOS())
        {
            var qlThumb = TryGenerateQuickLookThumbnail(filePath, cancellationToken);
            if (qlThumb is not null)
            {
                return new FilePreviewLoadResult(
                    FilePreviewKind.QuickLookThumbnail,
                    Image: qlThumb,
                    StatusNote: $"macOS Quick Look preview ({(string.IsNullOrWhiteSpace(ext) ? "file" : ext.ToUpperInvariant())})");
            }
        }

        return new FilePreviewLoadResult(
            FilePreviewKind.Unsupported,
            StatusNote: $"No preview available for '{(string.IsNullOrWhiteSpace(ext) ? "this file" : ext)}'. Click 'View File' to open in its app.");
    }

    private static Bitmap? TryLoadBitmap(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return Bitmap.DecodeToWidth(fs, 1000);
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

    private static Bitmap? TryGenerateQuickLookThumbnail(string filePath, CancellationToken cancellationToken)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "PeytonVaultQL_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "/usr/bin/qlmanage",
                ArgumentList = { "-t", "-s", "640", "-o", tempDir, filePath },
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });

            if (process is null)
            {
                return null;
            }

            if (!process.WaitForExit(3000))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                }

                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var generated = Directory.EnumerateFiles(tempDir, "*.png").FirstOrDefault();
            return generated is null ? null : TryLoadBitmap(generated);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
            catch
            {
            }
        }
    }
}
