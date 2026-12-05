using System;
using System.Threading;
using System.Threading.Tasks;
using OpenTabletArtist.Services;
using OpenTabletArtist.ViewModels;
using Xunit;

namespace OpenTabletArtist.Tests;

public class UpdateVersionTests
{
    [Theory]
    [InlineData("v0.86.4", "v0.86.5", true)]
    [InlineData("0.86.4", "v0.86.5", true)]      // the assembly version has no "v"
    [InlineData("v0.86.4", "v0.87.0", true)]
    [InlineData("v0.86.4", "v0.86.4.1", true)]   // a fourth part is a real release
    [InlineData("v0.86.4", "v0.86.4", false)]
    [InlineData("v0.86", "v0.86.0", false)]      // missing parts read as zero
    [InlineData("v0.86.5", "v0.86.4", false)]    // a dev build ahead of the release
    [InlineData("v0.86.10", "v0.86.9", false)]   // numeric, not alphabetical
    [InlineData("v0.86.4+abc123", "v0.86.5-beta.1", true)]
    public void IsNewer_ComparesReleasesNumerically(string current, string latest, bool expected)
        => Assert.Equal(expected, UpdateVersion.IsNewer(current, latest));

    [Theory]
    [InlineData("v?", "v0.86.5")]        // what AppVersionInfo shows when the version is unknown
    [InlineData("v0.86.4", "nightly")]
    [InlineData("v0.86.4", "")]
    [InlineData(null, "v0.86.5")]
    [InlineData("v0.86.4", "v1.2.3.4.5")]
    public void IsNewer_IsFalseWhenEitherVersionIsUnreadable(string? current, string latest)
        => Assert.False(UpdateVersion.IsNewer(current, latest));

    [Fact]
    public void ParseLatestRelease_ReadsTagAndPage()
    {
        var release = UpdateVersion.ParseLatestRelease(
            $$"""{"tag_name":"v0.86.5","html_url":"{{UpdateVersion.ReleasesUrl}}/tag/v0.86.5","draft":false}""");

        Assert.NotNull(release);
        Assert.Equal("v0.86.5", release!.Value.Tag);
        Assert.Equal(UpdateVersion.ReleasesUrl + "/tag/v0.86.5", release.Value.Url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"message":"API rate limit exceeded"}""")]
    [InlineData("""{"tag_name":"latest"}""")]
    public void ParseLatestRelease_IsNullForAnAnswerWithNoRelease(string json)
        => Assert.Null(UpdateVersion.ParseLatestRelease(json));

    /// <summary>The link comes out of a network answer and is handed to the OS to open, so anything that
    /// is not a page of this repository's releases is replaced by the releases list.</summary>
    [Theory]
    [InlineData("https://example.com/malware")]
    [InlineData("file:///etc/passwd")]
    [InlineData("http://github.com/somewhat69/OpenTabletArtist-RTM500-RTP700/releases/tag/v1")]
    [InlineData("https://github.com/someone-else/OpenTabletArtist-RTM500-RTP700/releases/tag/v1")]
    [InlineData(null)]
    public void SafeReleaseUrl_FallsBackToTheReleasesList(string? url)
        => Assert.Equal(UpdateVersion.ReleasesUrl, UpdateVersion.SafeReleaseUrl(url));
}

public class AboutViewModelUpdateTests
{
    private sealed class FakeChecker(UpdateCheckResult result) : IUpdateChecker
    {
        public int Calls { get; private set; }
        public Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellation = default)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private static readonly UpdateCheckResult Newer =
        new(UpdateCheckStatus.UpdateAvailable, "v99.0.0", UpdateVersion.ReleasesUrl + "/tag/v99.0.0");
    private static readonly UpdateCheckResult Same = new(UpdateCheckStatus.UpToDate, "v0.1.0", UpdateVersion.ReleasesUrl);
    private static readonly UpdateCheckResult Offline = new(UpdateCheckStatus.Failed, null, UpdateVersion.ReleasesUrl);

    private static (AboutViewModel Vm, FakeChecker Checker, System.Collections.Generic.Dictionary<string, string> Prefs)
        Open(UpdateCheckResult result, DateTime? now = null)
    {
        var prefs = new System.Collections.Generic.Dictionary<string, string>();
        var checker = new FakeChecker(result);
        var vm = new AboutViewModel(updates: checker,
            readPreference: key => prefs.GetValueOrDefault(key),
            writePreference: (key, value) => prefs[key] = value,
            utcNow: () => now ?? new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc));
        return (vm, checker, prefs);
    }

    [Fact]
    public async Task Check_ReportsANewerRelease_WithItsDownloadLink()
    {
        var (vm, _, _) = Open(Newer);

        await vm.CheckForUpdatesCommand.ExecuteAsync(null);

        Assert.True(vm.IsUpdateAvailable);
        Assert.Contains("v99.0.0", vm.UpdateStatus);
        Assert.Equal("Download v99.0.0", vm.DownloadLabel);
        Assert.Equal(Newer.ReleaseUrl, vm.LatestReleaseUrl);
        Assert.False(vm.IsCheckingForUpdates);
    }

    [Fact]
    public async Task Check_SaysSoWhenUpToDate_AndWhenOffline()
    {
        var (upToDate, _, _) = Open(Same);
        await upToDate.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.False(upToDate.IsUpdateAvailable);
        Assert.Contains("latest", upToDate.UpdateStatus);

        var (offline, _, _) = Open(Offline);
        await offline.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.False(offline.IsUpdateAvailable);
        Assert.Contains("Couldn't check", offline.UpdateStatus);
    }

    /// <summary>The startup check is opt-in: with the switch off, nothing goes to the network.</summary>
    [Fact]
    public async Task AutoCheck_DoesNothingUnlessSwitchedOn()
    {
        var (vm, checker, _) = Open(Newer);

        await vm.AutoCheckForUpdatesAsync();

        Assert.Equal(0, checker.Calls);
        Assert.False(vm.IsUpdateAvailable);
    }

    [Fact]
    public async Task AutoCheck_RunsOnceADay_AndStaysQuietUnlessThereIsAnUpdate()
    {
        var (vm, checker, prefs) = Open(Same);
        vm.AutoCheckForUpdates = true;
        Assert.Equal("true", prefs[AboutViewModel.AutoCheckKey]);

        await vm.AutoCheckForUpdatesAsync();
        Assert.Equal(1, checker.Calls);
        Assert.Equal("", vm.UpdateStatus); // "you are up to date" is not worth a line nobody asked for

        await vm.AutoCheckForUpdatesAsync(); // a restart within the day
        Assert.Equal(1, checker.Calls);
    }

    [Fact]
    public async Task AutoCheck_ShowsTheUpdateLine_WhenThereIsOne()
    {
        var (vm, _, _) = Open(Newer);
        vm.AutoCheckForUpdates = true;

        await vm.AutoCheckForUpdatesAsync();

        Assert.True(vm.IsUpdateAvailable);
        Assert.Contains("v99.0.0", vm.UpdateStatus);
    }

    [Fact]
    public void IsAutoCheckDue_AfterADay_OrWhenTheStampIsUnusable()
    {
        var now = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        static string Stamp(DateTime t) => t.ToString("o", System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(AboutViewModel.IsAutoCheckDue(null, now));
        Assert.True(AboutViewModel.IsAutoCheckDue("yesterday-ish", now));
        Assert.False(AboutViewModel.IsAutoCheckDue(Stamp(now.AddHours(-23)), now));
        Assert.True(AboutViewModel.IsAutoCheckDue(Stamp(now.AddHours(-24)), now));
        // A clock set back must not silence the check until it catches up.
        Assert.True(AboutViewModel.IsAutoCheckDue(Stamp(now.AddDays(3)), now));
    }
}
