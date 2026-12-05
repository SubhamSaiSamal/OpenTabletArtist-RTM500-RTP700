using System;
using System.IO;
using System.Linq;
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
/// <item>macOS: per-user LaunchAgent at <c>~/Library/LaunchAgents/</c> with <c>RunAtLoad</c>.</item>
/// </list>
/// All three register the executable with <c>--background</c> so sign-in starts tray-only (#381).
/// </summary>
public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "OpenTabletArtist";
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Command-line flag for tray-only launch at sign-in (#381).</summary>
    public const string BackgroundArgument = "--background";

    /// <summary>Whether this platform supports the run-at-startup toggle (Windows, Linux and macOS).</summary>
    public static bool IsSupported =>
        OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    /// <summary>launchd's name for the login job, and the plist's file name. Derived from the bundle
    /// identifier, with a suffix so it cannot be mistaken for the application itself.</summary>
    public const string MacLaunchAgentLabel = "com.thesevenpens.opentabletartist.autostart";

    /// <summary>Per-user LaunchAgent path on macOS.</summary>
    public static string MacLaunchAgentPath =>
        GetMacLaunchAgentPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    internal static string GetMacLaunchAgentPath(string home) =>
        Path.Combine(home, "Library", "LaunchAgents", MacLaunchAgentLabel + ".plist");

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
        if (OperatingSystem.IsMacOS()) return GetMacState(MacLaunchAgentPath, Environment.ProcessPath);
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
        if (OperatingSystem.IsMacOS())
            return SetMacEnabled(enabled, MacLaunchAgentPath, Environment.ProcessPath);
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

    // ── macOS: a per-user LaunchAgent ────────────────────────────────────────────────────────────

    /// <summary>
    /// The LaunchAgent property list that starts the executable in background tray mode at login.
    /// </summary>
    /// <remarks>
    /// <c>RunAtLoad</c> with no <c>KeepAlive</c>: launchd starts it once when the user logs in and leaves
    /// it alone after that, so Quit means quit. <c>LimitLoadToSessionType</c> keeps it out of SSH and
    /// other non-graphical sessions, where a tray application has nowhere to go. The file is only read at
    /// login, so writing or removing it takes effect from the next one; nothing is loaded into the
    /// running session, which already has the app open.
    /// </remarks>
    public static string FormatMacLaunchAgent(string exePath)
    {
        static string Xml(string value) => System.Security.SecurityElement.Escape(value) ?? "";
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" ");
        sb.Append("\"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n");
        sb.Append("<plist version=\"1.0\">\n<dict>\n");
        sb.Append($"  <key>Label</key>\n  <string>{MacLaunchAgentLabel}</string>\n");
        sb.Append("  <key>ProgramArguments</key>\n  <array>\n");
        sb.Append($"    <string>{Xml(exePath)}</string>\n");
        sb.Append($"    <string>{BackgroundArgument}</string>\n");
        sb.Append("  </array>\n");
        sb.Append("  <key>RunAtLoad</key>\n  <true/>\n");
        sb.Append("  <key>ProcessType</key>\n  <string>Interactive</string>\n");
        sb.Append("  <key>LimitLoadToSessionType</key>\n  <string>Aqua</string>\n");
        sb.Append("</dict>\n</plist>\n");
        return sb.ToString();
    }

    /// <summary>Extracts the executable path and <c>--background</c> flag from a LaunchAgent plist,
    /// returning false if it is malformed, names no program, or is switched off (<c>Disabled</c>).</summary>
    public static bool TryParseMacLaunchAgent(string? plist, out string exePath, out bool hasBackground)
    {
        exePath = "";
        hasBackground = false;
        if (string.IsNullOrWhiteSpace(plist)) return false;

        try
        {
            // The DOCTYPE names Apple's DTD by URL. It is neither fetched nor needed.
            var settings = new System.Xml.XmlReaderSettings
            {
                DtdProcessing = System.Xml.DtdProcessing.Ignore,
                XmlResolver = null,
            };
            using var reader = System.Xml.XmlReader.Create(new StringReader(plist), settings);
            var dict = System.Xml.Linq.XDocument.Load(reader).Root?.Element("dict");
            if (dict is null) return false;

            // A plist dict is a flat run of <key> elements, each followed by its value.
            System.Xml.Linq.XElement? ValueOf(string key) =>
                dict.Elements("key").FirstOrDefault(k => k.Value == key)?.ElementsAfterSelf().FirstOrDefault();

            if (ValueOf("Disabled")?.Name.LocalName == "true") return false;
            if (ValueOf("ProgramArguments") is not { Name.LocalName: "array" } arguments) return false;

            var args = arguments.Elements("string").Select(e => e.Value).ToList();
            if (args.Count == 0 || string.IsNullOrEmpty(args[0])) return false;
            exePath = args[0];
            hasBackground = args.Skip(1).Any(a => string.Equals(a, BackgroundArgument, StringComparison.OrdinalIgnoreCase));
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static StartupRegistryState GetMacState(string plistPath, string? currentProcessPath)
    {
        try
        {
            if (!File.Exists(plistPath)) return StartupRegistryState.Disabled;
            if (!TryParseMacLaunchAgent(File.ReadAllText(plistPath), out var exePath, out _))
                return StartupRegistryState.Disabled;
            if (string.IsNullOrEmpty(currentProcessPath)) return StartupRegistryState.StalePath;
            // An app dragged somewhere else, or translocated by Gatekeeper, leaves the agent pointing at
            // where it used to be.
            return string.Equals(exePath, currentProcessPath, StringComparison.Ordinal)
                ? StartupRegistryState.Enabled
                : StartupRegistryState.StalePath;
        }
        catch
        {
            return StartupRegistryState.Disabled;
        }
    }

    internal static bool SetMacEnabled(bool enabled, string plistPath, string? exePath)
    {
        try
        {
            if (enabled)
            {
                if (string.IsNullOrEmpty(exePath)) return false;
                Directory.CreateDirectory(Path.GetDirectoryName(plistPath)!);
                File.WriteAllText(plistPath, FormatMacLaunchAgent(exePath), Utf8NoBom);
            }
            else if (File.Exists(plistPath))
            {
                File.Delete(plistPath);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>Run-key / autostart / LaunchAgent state for the startup toggle (#382).</summary>
public enum StartupRegistryState
{
    Unsupported,
    Disabled,
    Enabled,
    StalePath,
}
