using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTabletArtist.Domain;
using OpenTabletArtist.Services;

namespace OpenTabletArtist.ViewModels;

/// <summary>
/// View model for the About page. First step of the page-view-model split (#14 phase 2):
/// the About page owns no shared state, so it moves cleanly out of <see cref="MainViewModel"/>.
/// The view is re-pointed to this VM via a DataContext binding, so navigation is unchanged.
/// </summary>
public partial class AboutViewModel : ObservableObject
{
    private readonly IDialogService? _dialogs;
    private readonly Func<string?>? _detectedTabletName;
    private readonly IUpdateChecker _updates;
    private readonly Func<string, string?> _readPreference;
    private readonly Action<string, string> _writePreference;
    private readonly Func<DateTime> _utcNow;

    /// <param name="dialogs">Used by the RESOURCES "Supported tablets" link to open the in-app catalog.
    /// Optional so the parameterless case (e.g. tests) keeps working.</param>
    /// <param name="detectedTabletName">Supplies the connected tablet to highlight in that dialog.</param>
    /// <param name="updates">Where "Check for updates" asks. Defaults to GitHub's latest-release endpoint.</param>
    /// <param name="readPreference">Reads a stored preference; defaults to <see cref="AppSettings"/>.</param>
    /// <param name="writePreference">Writes one; defaults to <see cref="AppSettings"/>.</param>
    /// <param name="utcNow">The clock the once-a-day rule reads; injectable for tests.</param>
    public AboutViewModel(IDialogService? dialogs = null, Func<string?>? detectedTabletName = null,
        IUpdateChecker? updates = null, Func<string, string?>? readPreference = null,
        Action<string, string>? writePreference = null, Func<DateTime>? utcNow = null)
    {
        _dialogs = dialogs;
        _detectedTabletName = detectedTabletName;
        _updates = updates ?? new GitHubUpdateChecker();
        _readPreference = readPreference ?? AppSettings.Get;
        _writePreference = writePreference ?? AppSettings.Set;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _autoCheckForUpdates = _readPreference(AutoCheckKey) == "true";
    }

    /// <summary>This project's GitHub repository.</summary>
    public string RepoUrl => "https://github.com/TheSevenPens/OpenTabletArtist";

    /// <summary>GitHub releases page (downloads + release notes).</summary>
    public string ReleasesUrl => $"{RepoUrl}/releases";

    /// <summary>The user documentation: the GitBook site synced from TheSevenPens/OpenTabletArtistDocs. Earlier
    /// builds pointed at the GitHub Pages site (which now redirects here) and, before that, at
    /// <c>docs/user/USERMANUAL.md</c> on GitHub, which is kept as a compatibility stub that leads here.</summary>
    public string UserManualUrl => "https://docs.sevenpens.com/opentabletartist";

    /// <summary>The manual's "Getting help" page — where to ask, and what to include when you do. Replaces
    /// the Help card that used to sit on Home (#568): the guidance outgrew a paragraph, and a page can say
    /// what to include in a post without turning the column into an essay. The Discord link lives there
    /// now, along with the reason it is the first stop rather than the OpenTabletDriver forums.</summary>
    public string HelpUrl => "https://docs.sevenpens.com/opentabletartist/get-help/help";

    /// <summary>App version, read from the assembly so it never drifts (the release workflow stamps
    /// the tag version at build). Moved here from the sidebar footer so version info lives on About.</summary>
    public string AppVersion { get; } = AppVersionInfo.Format(
        Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>"Version v0.6.0 BETA." — a closing sentence for the About paragraph rather than a line or
    /// a heading suffix of its own. The version is reference matter: worth having to hand when reporting a
    /// problem, not worth its own row in the column.</summary>
    public string AppVersionSentence => $"Version {AppVersion} BETA.";

    // ── Update check ─────────────────────────────────────────────────────────────────────────────

    /// <summary>Where the "check for me at startup" choice is kept. Off unless the artist turns it on:
    /// the app does not reach out to the network on its own account without being asked.</summary>
    public const string AutoCheckKey = "Updates:AutoCheck";

    /// <summary>When the last automatic check ran (UTC, round-trip format), so a restart does not repeat it.</summary>
    public const string LastAutoCheckKey = "Updates:LastAutoCheckUtc";

    /// <summary>How long an automatic check's answer stands before the next start asks again.</summary>
    public static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);

    /// <summary>Check quietly when the app starts, at most once a day. Opt-in.</summary>
    [ObservableProperty] private bool _autoCheckForUpdates;

    partial void OnAutoCheckForUpdatesChanged(bool value) =>
        _writePreference(AutoCheckKey, value ? "true" : "false");

    /// <summary>True while a check is on the wire; the button is unavailable until it returns.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    private bool _isCheckingForUpdates;

    /// <summary>A newer release than this build is published.</summary>
    [ObservableProperty] private bool _isUpdateAvailable;

    /// <summary>The line under the button: what the last check found. Empty until one has run.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdateStatus))]
    private string _updateStatus = "";

    public bool HasUpdateStatus => UpdateStatus.Length > 0;

    /// <summary>The page of the newer release, opened by the "Download" link.</summary>
    [ObservableProperty] private string _latestReleaseUrl = UpdateVersion.ReleasesUrl;

    /// <summary>The label of the "Download" link, naming the version it leads to.</summary>
    [ObservableProperty] private string _downloadLabel = "Download";

    private bool CanCheckForUpdates => !IsCheckingForUpdates;

    /// <summary>The "Check for updates" button: ask now, and say what came back either way.</summary>
    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    private Task CheckForUpdates() => RunCheckAsync(quiet: false);

    /// <summary>
    /// The startup check: only when the artist opted in, and only if the last one is older than
    /// <see cref="AutoCheckInterval"/>. Quiet, so a failure or "you are up to date" says nothing, and the
    /// only thing it can produce is the update line on Home.
    /// </summary>
    public Task AutoCheckForUpdatesAsync()
    {
        if (!AutoCheckForUpdates || !IsAutoCheckDue(_readPreference(LastAutoCheckKey), _utcNow()))
            return Task.CompletedTask;
        _writePreference(LastAutoCheckKey, _utcNow().ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        return RunCheckAsync(quiet: true);
    }

    /// <summary>Whether enough time has passed since <paramref name="lastCheck"/> to check again. A stamp
    /// that is missing, unreadable or in the future (a clock that was set back) counts as due.</summary>
    internal static bool IsAutoCheckDue(string? lastCheck, DateTime utcNow)
    {
        if (!DateTime.TryParse(lastCheck, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out var last))
            return true;
        var elapsed = utcNow - last.ToUniversalTime();
        return elapsed < TimeSpan.Zero || elapsed >= AutoCheckInterval;
    }

    private async Task RunCheckAsync(bool quiet)
    {
        if (IsCheckingForUpdates) return;
        IsCheckingForUpdates = true;
        if (!quiet) UpdateStatus = "Checking…";
        try
        {
            UpdateCheckResult result;
            try { result = await _updates.CheckAsync(AppVersion); }
            catch (Exception ex)
            {
                // The checker reports failures as a result; this is for one that does not.
                AppLog.Warn("The update check failed.", ex);
                result = new UpdateCheckResult(UpdateCheckStatus.Failed, null, UpdateVersion.ReleasesUrl);
            }

            switch (result.Status)
            {
                case UpdateCheckStatus.UpdateAvailable:
                    IsUpdateAvailable = true;
                    LatestReleaseUrl = result.ReleaseUrl;
                    DownloadLabel = $"Download {result.LatestVersion}";
                    UpdateStatus = $"{result.LatestVersion} is available. You have {AppVersion}.";
                    break;
                case UpdateCheckStatus.UpToDate:
                    IsUpdateAvailable = false;
                    if (!quiet) UpdateStatus = $"You have the latest release ({AppVersion}).";
                    break;
                default:
                    // A quiet check that could not reach GitHub leaves whatever was shown before.
                    if (!quiet) UpdateStatus = "Couldn't check for updates. Are you online?";
                    break;
            }
        }
        finally { IsCheckingForUpdates = false; }
    }

    /// <summary>Opens a URL in the user's default browser.</summary>
    /// <remarks>
    /// The four links this serves are constants on this class, so the helper's https-only rule changes
    /// nothing here today (#889). It is the default being the safe one rather than each caller being
    /// trusted to stay that way.
    /// </remarks>
    [RelayCommand]
    private void OpenUrl(string url) => Services.PlatformShell.OpenUrl(url);

    /// <summary>Show OTD's built-in supported-tablets catalog in an in-app dialog (#155), highlighting the
    /// connected tablet. The RESOURCES-card entry point — replaces the former standalone Home card.</summary>
    [RelayCommand]
    private async Task OpenSupportedTablets()
    {
        if (_dialogs == null) return;
        await _dialogs.ShowSupportedTabletsAsync(_detectedTabletName?.Invoke());
    }
}
