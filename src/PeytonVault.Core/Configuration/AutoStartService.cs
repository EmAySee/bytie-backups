using System.Diagnostics;
using System.Security;

namespace PeytonVault.Core.Configuration;

/// <summary>
/// Manages launching PeytonVault silently into the system tray / macOS menu bar at user sign-in.
/// </summary>
public sealed class AutoStartService
{
    public const string MacPlistLabel = "com.peytonvault.app";
    public const string TrayArgument = "--tray";
    private const string WindowsRunKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WindowsValueName = "PeytonVault";

    private readonly string _macLaunchAgentsDir;
    private readonly Func<string?> _executablePathProvider;

    public AutoStartService(
        string? macLaunchAgentsDir = null,
        Func<string?>? executablePathProvider = null)
    {
        _macLaunchAgentsDir = string.IsNullOrWhiteSpace(macLaunchAgentsDir)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents")
            : macLaunchAgentsDir;

        _executablePathProvider = executablePathProvider ?? (() => Environment.ProcessPath);
    }

    public string MacPlistPath => Path.Combine(_macLaunchAgentsDir, $"{MacPlistLabel}.plist");

    public bool IsEnabled()
    {
        if (OperatingSystem.IsMacOS())
        {
            return File.Exists(MacPlistPath);
        }

        if (OperatingSystem.IsWindows())
        {
            return IsWindowsRunEntryPresent();
        }

        return false;
    }

    public bool SetEnabled(bool enable)
    {
        if (OperatingSystem.IsMacOS())
        {
            return enable ? EnableMacLaunchAgent() : DisableMacLaunchAgent();
        }

        if (OperatingSystem.IsWindows())
        {
            return enable ? EnableWindowsRunEntry() : DisableWindowsRunEntry();
        }

        return false;
    }

    public bool EnableMacLaunchAgent()
    {
        var exePath = ResolveExecutablePath();
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return false;
        }

        Directory.CreateDirectory(_macLaunchAgentsDir);
        var plist = BuildMacLaunchAgentPlist(exePath);
        File.WriteAllText(MacPlistPath, plist);
        return true;
    }

    public bool DisableMacLaunchAgent()
    {
        if (File.Exists(MacPlistPath))
        {
            File.Delete(MacPlistPath);
        }

        return true;
    }

    public static string BuildMacLaunchAgentPlist(string executablePath)
    {
        var escapedExe = SecurityElement.Escape(executablePath) ?? executablePath;
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>Label</key>
                <string>{MacPlistLabel}</string>
                <key>ProgramArguments</key>
                <array>
                    <string>{escapedExe}</string>
                    <string>{TrayArgument}</string>
                </array>
                <key>RunAtLoad</key>
                <true/>
                <key>ProcessType</key>
                <string>Interactive</string>
            </dict>
            </plist>
            """;
    }

    private string? ResolveExecutablePath()
    {
        var path = _executablePathProvider();
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return Path.GetFullPath(path);
    }

    private static bool IsWindowsRunEntryPresent()
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "reg.exe",
                Arguments = $"query \"{WindowsRunKey}\" /v {WindowsValueName}",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (proc is null) return false;
            proc.WaitForExit(3000);
            return proc.ExitCode == 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private bool EnableWindowsRunEntry()
    {
        var exePath = ResolveExecutablePath();
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return false;
        }

        var commandValue = $"\\\"{exePath}\\\" {TrayArgument}";
        return RunRegCommand($"add \"{WindowsRunKey}\" /v {WindowsValueName} /t REG_SZ /d \"{commandValue}\" /f");
    }

    private static bool DisableWindowsRunEntry()
    {
        if (!IsWindowsRunEntryPresent())
        {
            return true;
        }

        return RunRegCommand($"delete \"{WindowsRunKey}\" /v {WindowsValueName} /f");
    }

    private static bool RunRegCommand(string arguments)
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "reg.exe",
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (proc is null) return false;
            proc.WaitForExit(3000);
            return proc.ExitCode == 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
