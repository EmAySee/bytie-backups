using Avalonia;

namespace PeytonVault.Mac;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new AvaloniaNativePlatformOptions
            {
                // Avoid Metal-only rendering paths so software-rendered macOS VMs and MacBooks render reliably.
                RenderingMode = [AvaloniaNativeRenderingMode.Software, AvaloniaNativeRenderingMode.OpenGl]
            })
            .WithInterFont()
            .LogToTrace();
}
