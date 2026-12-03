using System;

namespace OpenTabletArtist.Domain;

/// <summary>
/// Shared helpers for recognizing and selecting OpenTabletDriver output mode paths across Windows,
/// Linux, and macOS.
/// </summary>
public static class OutputModePaths
{
    public const string WinInkAbsoluteModePath = "VoiDPlugins.OutputMode.WinInkAbsoluteMode";
    public const string WinInkRelativeModePath = "VoiDPlugins.OutputMode.WinInkRelativeMode";
    public const string NativeAbsoluteModePath = "OpenTabletDriver.Desktop.Output.AbsoluteMode";
    public const string NativeRelativeModePath = "OpenTabletDriver.Desktop.Output.RelativeMode";
    public const string LinuxArtistModePath = "OpenTabletDriver.Desktop.Output.LinuxArtistMode";

    /// <summary>
    /// True for absolute positioning modes, including VoiD's <c>WinInkAbsoluteMode</c>, OTD's native
    /// <c>AbsoluteMode</c>, and <c>LinuxArtistMode</c> (OTD's default pressure/tilt virtual tablet on Linux).
    /// </summary>
    public static bool IsAbsolute(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        (path.Contains("Absolute", StringComparison.OrdinalIgnoreCase)
         || path.EndsWith(".LinuxArtistMode", StringComparison.OrdinalIgnoreCase)
         || path.Equals("LinuxArtistMode", StringComparison.OrdinalIgnoreCase));

    /// <summary>True for relative (mouse-like) output modes.</summary>
    public static bool IsRelative(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        path.Contains("Relative", StringComparison.OrdinalIgnoreCase);

    /// <summary>True for VoiDPlugins Windows Ink output modes.</summary>
    public static bool IsWinInk(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        path.Contains("WinInk", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Resolves the preferred OTD output mode path for the requested movement direction on the host OS.
    /// </summary>
    public static string PreferredMode(bool absolute, bool disableWinInk, bool isWindows, bool isLinux)
    {
        if (!isWindows || disableWinInk)
            return absolute ? (isLinux ? LinuxArtistModePath : NativeAbsoluteModePath) : NativeRelativeModePath;

        return absolute ? WinInkAbsoluteModePath : WinInkRelativeModePath;
    }
}
