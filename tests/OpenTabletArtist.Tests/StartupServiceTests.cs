using System;
using System.IO;
using OpenTabletArtist.Services;
using Xunit;

namespace OpenTabletArtist.Tests;

public class StartupServiceTests
{
    [Fact]
    public void FormatRunValue_IncludesBackgroundFlag()
    {
        var value = StartupService.FormatRunValue(@"C:\Apps\OpenTabletArtist.exe");
        Assert.Contains(StartupService.BackgroundArgument, value);
        Assert.Contains("OpenTabletArtist.exe", value);
    }

    [Fact]
    public void TryParseRunValue_ParsesQuotedExeAndFlag()
    {
        Assert.True(StartupService.TryParseRunValue(
            "\"C:\\Apps\\OpenTabletArtist.exe\" --background", out var exe, out var bg));
        Assert.Equal(@"C:\Apps\OpenTabletArtist.exe", exe);
        Assert.True(bg);
    }

    [Fact]
    public void TryParseRunValue_ParsesLegacyUnquotedEntry()
    {
        Assert.True(StartupService.TryParseRunValue(
            "C:\\Apps\\OpenTabletArtist.exe", out var exe, out var bg));
        Assert.Equal(@"C:\Apps\OpenTabletArtist.exe", exe);
        Assert.False(bg);
    }

    [Fact]
    public void RunValueMatchesCurrent_IsFalseForStalePath()
    {
        var current = Environment.ProcessPath;
        Assert.False(string.IsNullOrEmpty(current));
        Assert.False(StartupService.RunValueMatchesCurrent($"\"C:\\Old\\OpenTabletArtist.exe\" {StartupService.BackgroundArgument}"));
        Assert.True(StartupService.RunValueMatchesCurrent(StartupService.FormatRunValue(current!)));
    }

    [Fact]
    public void GetLinuxAutostartPath_UsesXdgConfigHomeWhenSet()
    {
        var path = StartupService.GetLinuxAutostartPath("/home/user/.custom-config", "/home/user/.config");
        Assert.Equal(Path.Combine("/home/user/.custom-config", "autostart", "OpenTabletArtist.desktop"), path);
    }

    [Fact]
    public void LinuxAutostart_WritesParsesDetectsStaleAndRemoves()
    {
        var temp = Path.Combine(Path.GetTempPath(), "ota-autostart-" + Guid.NewGuid().ToString("N"));
        var desktopFile = Path.Combine(temp, "autostart", "OpenTabletArtist.desktop");
        try
        {
            Assert.Equal(StartupRegistryState.Disabled, StartupService.GetLinuxState(desktopFile, "/opt/ota/OpenTabletArtist"));

            Assert.True(StartupService.SetLinuxEnabled(
                true, desktopFile, "/opt/ota/OpenTabletArtist", "/home/user/.local/share/icons/opentabletartist.png"));
            Assert.True(File.Exists(desktopFile));

            var raw = File.ReadAllText(desktopFile);
            Assert.Contains("Exec=\"/opt/ota/OpenTabletArtist\" --background", raw);
            Assert.Contains("X-GNOME-Autostart-enabled=true", raw);

            Assert.Equal(StartupRegistryState.Enabled, StartupService.GetLinuxState(desktopFile, "/opt/ota/OpenTabletArtist"));
            Assert.Equal(StartupRegistryState.StalePath, StartupService.GetLinuxState(desktopFile, "/home/user/new/OpenTabletArtist"));

            Assert.False(StartupService.TryParseLinuxAutostartExec(raw.Replace("=true", "=false"), out _, out _));

            Assert.True(StartupService.SetLinuxEnabled(false, desktopFile, "/opt/ota/OpenTabletArtist", null));
            Assert.False(File.Exists(desktopFile));
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); } catch { /* best-effort cleanup */ }
        }
    }
}
