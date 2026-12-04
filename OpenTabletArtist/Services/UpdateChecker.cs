using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace OpenTabletArtist.Services;

public enum UpdateCheckStatus
{
    /// <summary>The running build is the latest release, or newer than it.</summary>
    UpToDate,
    /// <summary>A newer release is published.</summary>
    UpdateAvailable,
    /// <summary>The check did not complete (offline, rate-limited, an answer that could not be read).</summary>
    Failed,
}

/// <summary>What a check found. <see cref="LatestVersion"/> is display-ready ("v0.86.5") and
/// <see cref="ReleaseUrl"/> is always an https link on this project's releases.</summary>
public sealed record UpdateCheckResult(UpdateCheckStatus Status, string? LatestVersion, string ReleaseUrl);

/// <summary>Asks whether a newer release exists (an interface so the About view model is testable
/// without a network).</summary>
public interface IUpdateChecker
{
    Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellation = default);
}

/// <summary>
/// The pure half of the update check: reading a release out of GitHub's answer and deciding whether it is
/// newer than the running build. No network, so every rule here is unit-tested.
/// </summary>
public static class UpdateVersion
{
    /// <summary>The repository releases are published from.</summary>
    public const string Repository = "somewhat69/OpenTabletArtist-RTM500-RTP700";

    /// <summary>Where a person downloads a release.</summary>
    public const string ReleasesUrl = "https://github.com/" + Repository + "/releases";

    /// <summary>GitHub's "latest published, non-prerelease release" endpoint.</summary>
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/" + Repository + "/releases/latest";

    /// <summary>
    /// A release tag or assembly version as a comparable <see cref="Version"/>: a leading <c>v</c>, a
    /// prerelease suffix (<c>-beta.1</c>) and build metadata (<c>+abc123</c>) are dropped, and missing
    /// parts read as zero, so <c>v0.86</c> and <c>0.86.0.0</c> are the same release.
    /// </summary>
    public static bool TryParse(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        var v = text?.Trim();
        if (string.IsNullOrEmpty(v)) return false;
        if (v[0] is 'v' or 'V') v = v[1..];
        var cut = v.IndexOfAny(['-', '+', ' ']);
        if (cut >= 0) v = v[..cut];

        var parts = v.Split('.');
        if (parts.Length is 0 or > 4) return false;
        var numbers = new int[4];
        for (int i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out numbers[i]))
                return false;
        version = new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
        return true;
    }

    /// <summary>Whether <paramref name="latest"/> is a later release than <paramref name="current"/>.
    /// False when either cannot be read: an unparseable tag must not nag anyone to "update".</summary>
    public static bool IsNewer(string? current, string? latest) =>
        TryParse(current, out var have) && TryParse(latest, out var offered) && offered > have;

    /// <summary>The tag and page of the release in GitHub's JSON answer, or null when it holds none.</summary>
    public static (string Tag, string Url)? ParseLatestRelease(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var release = JObject.Parse(json);
            var tag = release["tag_name"]?.ToString();
            if (string.IsNullOrWhiteSpace(tag) || !TryParse(tag, out _)) return null;
            return (tag.Trim(), SafeReleaseUrl(release["html_url"]?.ToString()));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// The link to open for a release: the one GitHub returned when it is an https page of this
    /// repository, and the releases list otherwise. The link comes out of a network answer and ends up
    /// handed to the OS to open, so it is not taken on trust.
    /// </summary>
    public static string SafeReleaseUrl(string? url) =>
        url is not null && url.StartsWith(ReleasesUrl + "/", StringComparison.OrdinalIgnoreCase)
            ? url
            : ReleasesUrl;

    /// <summary>A tag as the About page shows versions: with a leading <c>v</c>.</summary>
    public static string Display(string tag) => tag.StartsWith('v') || tag.StartsWith('V') ? "v" + tag[1..] : "v" + tag;
}

/// <summary>Checks GitHub's latest-release endpoint. One anonymous GET, no token, nothing sent about the
/// machine beyond what any web request carries.</summary>
public sealed class GitHubUpdateChecker : IUpdateChecker
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        // GitHub's API refuses requests without a User-Agent.
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("OpenTabletArtist", "1.0"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public async Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellation = default)
    {
        try
        {
            var json = await Http.GetStringAsync(UpdateVersion.LatestReleaseApiUrl, cancellation);
            if (UpdateVersion.ParseLatestRelease(json) is not { } release)
                return new UpdateCheckResult(UpdateCheckStatus.Failed, null, UpdateVersion.ReleasesUrl);

            var status = UpdateVersion.IsNewer(currentVersion, release.Tag)
                ? UpdateCheckStatus.UpdateAvailable
                : UpdateCheckStatus.UpToDate;
            return new UpdateCheckResult(status, UpdateVersion.Display(release.Tag), release.Url);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, null, UpdateVersion.ReleasesUrl);
        }
    }
}
