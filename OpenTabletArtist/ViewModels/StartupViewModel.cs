using System;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenTabletArtist.Services;

namespace OpenTabletArtist.ViewModels;

/// <summary>
/// View model for the Startup card (Settings → System): auto-run toggle backed by the per-user
/// Windows Run registry key, the Linux XDG autostart entry
/// (<c>~/.config/autostart/OpenTabletArtist.desktop</c>) or a macOS LaunchAgent
/// (<c>~/Library/LaunchAgents/</c>).
/// </summary>
public partial class StartupViewModel : ObservableObject
{
    private bool _suppressRegistryWrite;

    public StartupViewModel()
    {
        RefreshFromRegistry();
    }

    /// <summary>Whether the run-at-startup toggle is available (Windows, Linux and macOS).</summary>
    public bool StartupSupported => StartupService.IsSupported;

    /// <summary>Platform-appropriate toggle label.</summary>
    public string ToggleLabel => OperatingSystem.IsWindows()
        ? "Start OpenTabletArtist when Windows starts"
        : "Start OpenTabletArtist at login";

    /// <summary>Launch OpenTabletArtist when signing in (Windows Run key, Linux XDG autostart or macOS
    /// LaunchAgent). (#360)</summary>
    [ObservableProperty] private bool _startWithWindows;

    /// <summary>Shown when the startup entry write fails or the stored path is stale (#382).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRegistryMessage))]
    private string _registryMessage = "";

    public bool HasRegistryMessage => !string.IsNullOrEmpty(RegistryMessage);

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_suppressRegistryWrite) return;
        if (StartupService.SetEnabled(value))
        {
            RegistryMessage = "";
            return;
        }

        _suppressRegistryWrite = true;
        StartWithWindows = StartupService.IsEnabled;
        _suppressRegistryWrite = false;
        RegistryMessage = WriteFailureMessage(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS());
    }

    /// <summary>What to say when the startup entry could not be written, naming the thing that failed on
    /// this OS. Pure (the OS is passed in), so each wording is testable.</summary>
    internal static string WriteFailureMessage(bool isWindows, bool isMacOS) =>
        isWindows ? "Couldn't update startup settings. The registry may be locked by policy."
        : isMacOS ? "Couldn't update the login item (~/Library/LaunchAgents/"
                    + StartupService.MacLaunchAgentLabel + ".plist)."
        : "Couldn't update Linux autostart settings (~/.config/autostart/OpenTabletArtist.desktop).";

    private void RefreshFromRegistry()
    {
        _suppressRegistryWrite = true;
        StartWithWindows = StartupService.IsEnabled;
        _suppressRegistryWrite = false;
        RegistryMessage = StartupService.GetState() switch
        {
            StartupRegistryState.StalePath =>
                "Startup is enabled but points at an old install path. Toggle off and on to repair.",
            _ => "",
        };
    }
}
