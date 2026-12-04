using System;
using System.IO;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;

namespace OpenTabletArtist.Services;

/// <summary>
/// Manages whether OpenTabletArtist launches when the user signs in:
/// <list type="bullet">
/// <item>Windows: per-user <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> registry key.</item>
/// <item>Linux: XDG autostart entry at <c>$XDG_CONFIG_HOME/autostart/OpenTabletArtist.desktop</c>
/// (default <c>~/.config/autostart/OpenTabletArtist.desktop</c>).</item>
/// </list>
/// Both register <c>"{exe}" --background</c> so sign-in starts tray-only (#381).
/// </summary>
public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "OpenTabletArtist";
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Command-line flag for tray-only launch at sign-in (#381).</summary>
    public const string BackgroundArgument = "--background";

    /// <summary>Whether this platform supports the run-at-startup toggle (Windows and Linux).</summary>
    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsLinux();

    /// <summary>Per-user XDG autostart entry path on Linux.</summary>
    public static string LinuxAutostartPath =>
        GetLinuxAutostartPath(
            Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    internal static string GetLinuxAutostartPath(string? xdgConfigHome, string appDataFallback)
    {
        var baseDir = !string.IsNullOrWhiteSpace(xdgConfigHome) ? xdgConfigHome : appDataFallback;
        return Path.Combine(baseDir, "autostart", "OpenTabletArtist.desktop");
    }

    /// <summary>True when startup is enabled and points at the current executable.</summary>
    public static bool IsEnabled => GetState() == StartupRegistryState.Enabled;

    /// <summary>Current startup configuration state (#382).</summary>
    public static StartupRegistryState GetState()
    {
        if (OperatingSystem.IsWindows()) return GetWindowsState();
        if (OperatingSystem.IsLinux()) return GetLinuxState(LinuxAutostartPath, Environment.ProcessPath);
        return StartupRegistryState.Unsupported;
    }

    [SupportedOSPlatform("windows")]
    private static StartupRegistryState GetWindowsState()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            var value = key?.GetValue(ValueName) as string;
            if (string.IsNullOrWhiteSpace(value)) return StartupRegistryState.Disabled;
            return RunValueMatchesCurrent(value) ? StartupRegistryState.Enabled : StartupRegistryState.StalePath;
        }
        catch
        {
            return StartupRegistryState.Disabled;
        }
    }

    internal static StartupRegistryState GetLinuxState(string autostartPath, string? currentProcessPath)
    {
        try
        {
            if (!File.Exists(autostartPath)) return StartupRegistryState.Disabled;
            var content = File.ReadAllText(autostartPath);
            if (!TryParseLinuxAutostartExec(content, out var exePath, out _))
                return StartupRegistryState.Disabled;
            if (string.IsNullOrEmpty(currentProcessPath)) return StartupRegistryState.StalePath;
            return string.Equals(exePath, currentProcessPath, StringComparison.Ordinal)
                ? StartupRegistryState.Enabled
                : StartupRegistryState.StalePath;
        }
        catch
        {
            return StartupRegistryState.Disabled;
        }
    }

    /// <summary>Builds the command value: quoted exe + background flag (#381).</summary>
    public static string FormatRunValue(string exePath) => $"\"{exePath}\" {BackgroundArgument}";

    /// <summary>Formats an XDG autostart <c>.desktop</c> file launching the executable in background tray mode.</summary>
    public static string FormatLinuxAutostartEntry(string exePath, string? iconPath = null)
    {
        var sb = new StringBuilder();
        sb.Append("[Desktop Entry]\n");
        sb.Append("Type=Application\n");
        sb.Append("Name=OpenTabletArtist\n");
        sb.Append("Comment=Alternative GUI for OpenTabletDriver\n");
        sb.Append($"Exec={FormatRunValue(exePath)}\n");
        if (!string.IsNullOrEmpty(iconPath))
            sb.Append($"Icon={iconPath}\n");
        sb.Append("Terminal=false\n");
        sb.Append("Categories=Graphics;\n");
        sb.Append("StartupWMClass=OpenTabletArtist\n");
        sb.Append("X-GNOME-Autostart-enabled=true\n");
        return sb.ToString();
    }

    /// <summary>Extracts the executable path and <c>--background</c> flag from an XDG autostart entry,
    /// returning false if the entry is malformed or explicitly disabled (<c>Hidden=true</c> /
    /// <c>X-GNOME-Autostart-enabled=false</c>).</summary>
    public static bool TryParseLinuxAutostartExec(string? desktopContent, out string exePath, out bool hasBackground)
    {
        exePath = "";
        hasBackground = false;
        if (string.IsNullOrWhiteSpace(desktopContent)) return false;

        string? execValue = null;
        bool inDesktopSection = true;
        foreach (var raw in desktopContent.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inDesktopSection = string.Equals(line, "[Desktop Entry]", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inDesktopSection) continue;

            if (line.Equals("Hidden=true", StringComparison.OrdinalIgnoreCase))
                return false;
            if (line.Equals("X-GNOME-Autostart-enabled=false", StringComparison.OrdinalIgnoreCase))
                return false;
            if (line.StartsWith("Exec=", StringComparison.Ordinal))
                execValue = line["Exec=".Length..];
        }

        return TryParseRunValue(execValue, out exePath, out hasBackground);
    }

    /// <summary>Parses a Run-key or Exec value into exe path and whether --background is present.</summary>
    public static bool TryParseRunValue(string? value, out string exePath, out bool hasBackground)
    {
        exePath = "";
        hasBackground = false;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var trimmed = value.Trim();
        if (trimmed.StartsWith('"'))
        {
            var end = trimmed.IndexOf('"', 1);
            if (end < 0) return false;
            exePath = trimmed[1..end];
            var rest = trimmed[(end + 1)..].Trim();
            hasBackground = rest.Contains(BackgroundArgument, StringComparison.OrdinalIgnoreCase);
            return !string.IsNullOrEmpty(exePath);
        }

        var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;
        exePath = parts[0].Trim('"');
        hasBackground = trimmed.Contains(BackgroundArgument, StringComparison.OrdinalIgnoreCase);
        return !string.IsNullOrEmpty(exePath);
    }

    /// <summary>Whether a stored Run value targets the current process executable (#382).</summary>
    public static bool RunValueMatchesCurrent(string? value)
    {
        var current = Environment.ProcessPath;
        if (string.IsNullOrEmpty(current) || !TryParseRunValue(value, out var exe, out _)) return false;
        return string.Equals(exe, current, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Adds or removes the startup entry. Returns false if it can't be updated.</summary>
    public static bool SetEnabled(bool enabled)
    {
        if (OperatingSystem.IsWindows()) return SetWindowsEnabled(enabled);
        if (OperatingSystem.IsLinux())
            return SetLinuxEnabled(enabled, LinuxAutostartPath, Environment.ProcessPath, DesktopEntry.TryWriteIcon());
        return false;
    }

    [SupportedOSPlatform("windows")]
    private static bool SetWindowsEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key is null) return false;

            if (enabled)
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return false;
                key.SetValue(ValueName, FormatRunValue(exe));
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static bool SetLinuxEnabled(bool enabled, string autostartPath, string? exePath, string? iconPath)
    {
        try
        {
            if (enabled)
            {
                if (string.IsNullOrEmpty(exePath)) return false;
                Directory.CreateDirectory(Path.GetDirectoryName(autostartPath)!);
                File.WriteAllText(autostartPath, FormatLinuxAutostartEntry(exePath, iconPath), Utf8NoBom);
            }
            else if (File.Exists(autostartPath))
            {
                File.Delete(autostartPath);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>Run-key / autostart state for the startup toggle (#382).</summary>
public enum StartupRegistryState
{
    Unsupported,
    Disabled,
    Enabled,
    StalePath,
}
