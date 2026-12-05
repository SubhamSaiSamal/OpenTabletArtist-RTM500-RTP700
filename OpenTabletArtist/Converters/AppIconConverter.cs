using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using OpenTabletArtist.Domain;

namespace OpenTabletArtist.Converters;

/// <summary>
/// Resolves an application preset key or process/display name to its 24×24 vector
/// <see cref="Geometry"/> in <c>Themes/Icons.axaml</c>, falling back to <c>IconApplication</c>.
/// </summary>
public sealed class AppIconConverter : IValueConverter
{
    public static readonly AppIconConverter Instance = new();

    private static readonly (string Rule, string Key)[] KnownApps =
    [
        ("krita", "IconAppKrita"),
        ("photoshop", "IconAppPhotoshop"),
        ("csp", "IconAppClipStudio"),
        ("clip studio paint", "IconAppClipStudio"),
        ("clip studio", "IconAppClipStudio"),
        ("blender", "IconAppBlender"),
        ("gimp", "IconAppGimp"),
        ("aseprite", "IconAppAseprite"),
        ("figma", "IconAppFigma"),
        ("illustrator", "IconAppIllustrator"),
        ("inkscape", "IconAppInkscape"),
        ("sai", "IconAppSai"),
        ("painttool sai", "IconAppSai"),
        ("affinity", "IconAppAffinity"),
        ("zbrush", "IconAppZBrush"),
        ("premiere pro", "IconAppPremiere"),
        ("premiere", "IconAppPremiere"),
        ("resolve", "IconAppResolve"),
        ("davinci resolve", "IconAppResolve"),
        ("video", "IconAppVideo"),
        ("chrome", "IconAppChrome"),
        ("google chrome", "IconAppChrome"),
        ("msedge", "IconAppEdge"),
        ("microsoft edge", "IconAppEdge"),
        ("edge", "IconAppEdge"),
        ("firefox", "IconAppFirefox"),
        ("osu!", "IconAppOsu"),
        ("osu", "IconAppOsu"),
        ("general", "IconAppGeneral"),
        ("browser", "IconAppBrowser"),
    ];

    public static string ResourceKeyFor(string? appKeyOrName)
    {
        if (string.IsNullOrWhiteSpace(appKeyOrName)) return "IconApplication";

        var normalized = AppAutoSwitchRules.Normalize(appKeyOrName);
        foreach (var (rule, key) in KnownApps)
        {
            if (normalized == rule || AppAutoSwitchRules.Matches(rule, appKeyOrName))
                return key;
        }
        return "IconApplication";
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string s || string.IsNullOrWhiteSpace(s)) return null;
        return TryIcon(ResourceKeyFor(s)) ?? TryIcon("IconApplication");
    }

    private static Geometry? TryIcon(string key) =>
        Application.Current?.TryFindResource(key, out var found) == true && found is Geometry geo
            ? geo
            : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
