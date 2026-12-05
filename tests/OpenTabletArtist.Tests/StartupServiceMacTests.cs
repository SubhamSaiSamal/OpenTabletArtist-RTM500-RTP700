using System;
using System.IO;
using OpenTabletArtist.Services;
using OpenTabletArtist.ViewModels;
using Xunit;

namespace OpenTabletArtist.Tests;

/// <summary>The macOS LaunchAgent half of <see cref="StartupService"/>. Everything here takes its paths
/// as arguments, so it runs on any OS and never touches the real <c>~/Library/LaunchAgents</c>.</summary>
public class StartupServiceMacTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ota-launchagent-" + Guid.NewGuid().ToString("N"));
    private string Plist => Path.Combine(_dir, "LaunchAgents", StartupService.MacLaunchAgentLabel + ".plist");
    private const string Exe = "/Applications/OpenTabletArtist.app/Contents/MacOS/OpenTabletArtist";

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* nothing was written */ }
    }

    [Fact]
    public void LaunchAgentPath_IsUnderTheUsersLibrary()
        => Assert.Equal(
            Path.Combine("/Users/artist", "Library", "LaunchAgents", "com.thesevenpens.opentabletartist.autostart.plist"),
            StartupService.GetMacLaunchAgentPath("/Users/artist"));

    [Fact]
    public void LaunchAgent_RoundTrips_ExecutableAndBackgroundFlag()
    {
        var plist = StartupService.FormatMacLaunchAgent(Exe);

        Assert.True(StartupService.TryParseMacLaunchAgent(plist, out var exe, out var background));
        Assert.Equal(Exe, exe);
        Assert.True(background);
        // Started once at login and left alone: no KeepAlive, so Quit means quit.
        Assert.Contains("<key>RunAtLoad</key>", plist);
        Assert.DoesNotContain("KeepAlive", plist);
        Assert.Contains(StartupService.MacLaunchAgentLabel, plist);
    }

    /// <summary>A path is text inside XML: an ampersand or angle bracket in a folder name must survive.</summary>
    [Fact]
    public void LaunchAgent_EscapesThePath()
    {
        const string awkward = "/Users/a&b/<Apps>/Open \"Tablet\" Artist.app/Contents/MacOS/OpenTabletArtist";

        var plist = StartupService.FormatMacLaunchAgent(awkward);

        Assert.DoesNotContain("a&b", plist);
        Assert.True(StartupService.TryParseMacLaunchAgent(plist, out var exe, out _));
        Assert.Equal(awkward, exe);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a plist")]
    [InlineData("<plist version=\"1.0\"><dict><key>Label</key><string>x</string></dict></plist>")]
    [InlineData("<plist version=\"1.0\"><dict><key>ProgramArguments</key><array/></dict></plist>")]
    public void TryParse_RejectsAPlistThatNamesNoProgram(string plist)
        => Assert.False(StartupService.TryParseMacLaunchAgent(plist, out _, out _));

    [Fact]
    public void TryParse_TreatsADisabledAgentAsOff()
    {
        var disabled = StartupService.FormatMacLaunchAgent(Exe)
            .Replace("<key>RunAtLoad</key>", "<key>Disabled</key>\n  <true/>\n  <key>RunAtLoad</key>");

        Assert.False(StartupService.TryParseMacLaunchAgent(disabled, out _, out _));
    }

    [Fact]
    public void SetMacEnabled_WritesAndRemovesTheAgent_AndStateFollows()
    {
        Assert.Equal(StartupRegistryState.Disabled, StartupService.GetMacState(Plist, Exe));

        Assert.True(StartupService.SetMacEnabled(true, Plist, Exe)); // creates LaunchAgents if missing
        Assert.Equal(StartupRegistryState.Enabled, StartupService.GetMacState(Plist, Exe));
        // The app was moved (or translocated) since: the agent points at where it used to be.
        Assert.Equal(StartupRegistryState.StalePath, StartupService.GetMacState(Plist, "/Users/artist/Downloads/OpenTabletArtist"));

        Assert.True(StartupService.SetMacEnabled(false, Plist, Exe));
        Assert.False(File.Exists(Plist));
        Assert.Equal(StartupRegistryState.Disabled, StartupService.GetMacState(Plist, Exe));
        Assert.True(StartupService.SetMacEnabled(false, Plist, Exe)); // removing what is not there is fine
    }

    [Fact]
    public void SetMacEnabled_FailsWithoutAnExecutablePath()
        => Assert.False(StartupService.SetMacEnabled(true, Plist, exePath: null));

    [Fact]
    public void WriteFailureMessage_NamesWhatFailedOnEachPlatform()
    {
        Assert.Contains("registry", StartupViewModel.WriteFailureMessage(isWindows: true, isMacOS: false));
        Assert.Contains("LaunchAgents", StartupViewModel.WriteFailureMessage(isWindows: false, isMacOS: true));
        Assert.Contains("autostart", StartupViewModel.WriteFailureMessage(isWindows: false, isMacOS: false));
    }
}
