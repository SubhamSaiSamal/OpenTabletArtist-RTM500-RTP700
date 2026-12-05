using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenTabletArtist.Domain;

/// <summary>A curated application offered as a one-click option when linking a preset for
/// automatic per-app switching.</summary>
public sealed record PredefinedAutoSwitchApp(string DisplayName, string RuleName, string Description);

/// <summary>
/// The matching rules behind per-app preset switching: how an application name the artist typed is
/// compared with the names the OS gives the focused application. Pure, so the rules are testable without
/// a desktop.
/// </summary>
public static class AppAutoSwitchRules
{
    /// <summary>Common drawing, design, 3D, video, and browser applications offered as one-click choices
    /// when linking a preset. Every <see cref="PredefinedAutoSwitchApp.RuleName"/> matches via
    /// <see cref="Matches"/> across Windows, macOS, and Linux.</summary>
    public static IReadOnlyList<PredefinedAutoSwitchApp> PredefinedApps { get; } =
    [
        new("Krita", "krita", "Krita (krita / org.kde.krita)"),
        new("Photoshop", "Photoshop", "Adobe Photoshop"),
        new("Clip Studio Paint", "Clip Studio Paint", "Clip Studio Paint (CLIPStudioPaint)"),
        new("Blender", "blender", "Blender 3D"),
        new("GIMP", "gimp", "GIMP (GNU Image Manipulation Program)"),
        new("Aseprite", "aseprite", "Aseprite pixel art editor"),
        new("Figma", "Figma", "Figma desktop app"),
        new("Illustrator", "Illustrator", "Adobe Illustrator"),
        new("Inkscape", "inkscape", "Inkscape vector editor"),
        new("PaintTool SAI", "sai", "PaintTool SAI"),
        new("Affinity", "Affinity", "Affinity Photo / Designer / Publisher"),
        new("ZBrush", "ZBrush", "Maxon ZBrush"),
        new("Premiere Pro", "Premiere Pro", "Adobe Premiere Pro"),
        new("DaVinci Resolve", "Resolve", "DaVinci Resolve"),
        new("Chrome", "chrome", "Google Chrome"),
        new("Edge", "msedge", "Microsoft Edge"),
        new("Firefox", "firefox", "Mozilla Firefox"),
        new("osu!", "osu!", "osu! rhythm game"),
    ];

    /// <summary>The master switch. Default off: nothing changes presets on its own until asked to.</summary>
    public const string EnabledKey = "AutoSwitch:Enabled";

    /// <summary>Prefix of the per-preset list of applications ("AutoSwitchApps:Krita" → "krita|org.kde.krita").</summary>
    public const string AppsKeyPrefix = "AutoSwitchApps:";

    public static string AppsKey(string preset) => AppsKeyPrefix + preset;

    /// <summary>How a list is stored. Not a comma, which is what people type between names.</summary>
    private const char StoredSeparator = '|';

    /// <summary>A name as it is compared: trimmed, lower-case, and without the <c>.exe</c> or
    /// <c>.app</c> a person copies along with it from a task manager or Finder.</summary>
    public static string Normalize(string? name)
    {
        var n = (name ?? "").Trim().ToLowerInvariant();
        foreach (var suffix in new[] { ".exe", ".app" })
            if (n.EndsWith(suffix, StringComparison.Ordinal)) n = n[..^suffix.Length];
        return n.Trim();
    }

    /// <summary>The names in what a person typed ("krita, Photoshop; Clip Studio Paint") or in a stored
    /// list, de-duplicated, in the order given.</summary>
    public static IReadOnlyList<string> ParseList(string? text)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var names = new List<string>();
        foreach (var part in (text ?? "").Split([',', ';', '\n', '\r', StoredSeparator],
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (Normalize(part).Length > 0 && seen.Add(Normalize(part)))
                names.Add(part);
        return names;
    }

    public static string FormatStored(IEnumerable<string> names) => string.Join(StoredSeparator, names);

    /// <summary>How a list reads on a preset's row.</summary>
    public static string FormatDisplay(IEnumerable<string> names) => string.Join(", ", names);

    private static string[] Words(string normalized) =>
        normalized.Split([' ', '.', '-', '_', '/', '\\'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Whether a rule names the application. Exact (after <see cref="Normalize"/>), or exact ignoring
    /// spaces ("clip studio paint" and <c>CLIPStudioPaint.exe</c>), or the rule's words appear together
    /// in the name ("photoshop" in "Adobe Photoshop 2025", "krita" in <c>org.kde.krita</c>).
    /// </summary>
    /// <remarks>
    /// Whole words, not substrings: "code" must not match "Xcode", and a two-letter rule must not match
    /// half the applications on the machine.
    /// </remarks>
    public static bool Matches(string rule, string appName)
    {
        var r = Normalize(rule);
        var a = Normalize(appName);
        if (r.Length == 0 || a.Length == 0) return false;
        if (r == a || r.Replace(" ", "") == a.Replace(" ", "")) return true;

        var ruleWords = Words(r);
        var appWords = Words(a);
        if (ruleWords.Length == 0 || ruleWords.Length > appWords.Length) return false;
        for (int start = 0; start + ruleWords.Length <= appWords.Length; start++)
            if (appWords.AsSpan(start, ruleWords.Length).SequenceEqual(ruleWords))
                return true;
        return false;
    }

    /// <summary>
    /// The preset to load for an application known by <paramref name="appNames"/>, or null when no rule
    /// names it. Rules are tried in the order given; the first preset with a matching rule wins, so the
    /// answer does not depend on which of an application's names matched.
    /// </summary>
    public static string? Match(
        IEnumerable<(string Preset, IReadOnlyList<string> Apps)> rules, IReadOnlyList<string> appNames)
    {
        foreach (var (preset, apps) in rules)
            if (apps.Any(rule => appNames.Any(name => Matches(rule, name))))
                return preset;
        return null;
    }
}

/// <summary>
/// Decides, poll by poll, when a focus change should load a preset. Holds the only state the decision
/// needs, and no clock or OS call, so the timing rules are testable as a sequence of observations.
/// </summary>
/// <remarks>
/// Two rules keep it from fighting the artist.
/// <para>
/// A focus has to be seen on two polls running before it counts. Alt-tabbing past an application, or a
/// splash window that takes focus for a moment, does not load anything.
/// </para>
/// <para>
/// One focus, one attempt. Whatever comes of the attempt (loaded, refused because there are unsaved
/// changes, failed), the same uninterrupted focus is not tried again; and the artist loading a different
/// preset by hand while still in the application is left alone until they leave it and come back.
/// </para>
/// </remarks>
public sealed class AutoSwitchDecider
{
    private (int ProcessId, string Name)? _focus;
    private int _seen;

    /// <summary>The polls a focus must last before it is acted on.</summary>
    public const int SettledPolls = 2;

    /// <summary>
    /// Take one observation. Returns the preset to load now, or null.
    /// </summary>
    /// <param name="focus">The focused application's id and display name, or null when unknown.</param>
    /// <param name="isSelf">The focused application is this one.</param>
    /// <param name="presetForFocus">The preset the rules give for it, or null.</param>
    /// <param name="loadedPreset">The preset most recently loaded by any route, or null.</param>
    public string? Observe((int ProcessId, string Name)? focus, bool isSelf, string? presetForFocus, string? loadedPreset)
    {
        if (focus is null)
        {
            // Unknown is not "left the application": a desktop that cannot name the focused window for a
            // moment must not make the next poll look like a fresh arrival.
            return null;
        }

        if (focus != _focus)
        {
            _focus = focus;
            _seen = 1;
            return null;
        }

        _seen++;
        if (_seen != SettledPolls) return null; // not settled yet, or already acted on
        if (isSelf || presetForFocus is null) return null;
        return string.Equals(presetForFocus, loadedPreset, StringComparison.OrdinalIgnoreCase)
            ? null
            : presetForFocus;
    }

    public void Reset()
    {
        _focus = null;
        _seen = 0;
    }
}
