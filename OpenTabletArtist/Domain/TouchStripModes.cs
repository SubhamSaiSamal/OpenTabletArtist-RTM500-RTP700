using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenTabletArtist.Domain;

/// <summary>
/// The rules behind "cycle the touch strip's mode", the way a Wacom Touch Ring's centre button steps
/// through its functions. A mode is one of an application's slide pairs from <see cref="AppScrollPresets"/>
/// (Brush Size, Canvas Zoom, Rotate Canvas…). Pure, so the cycle is testable without a tablet.
/// </summary>
public static class TouchStripModes
{
    /// <summary>How many of an application's pairs the cycle holds until the artist chooses their own.
    /// Three is what a ring's indicator lights teach people to expect, and few enough to keep in your
    /// head without looking at the tablet.</summary>
    public const int DefaultModeCount = 3;

    /// <summary>Where the artist's choice of modes for a strip is kept (pair ids, comma-separated).</summary>
    public static string IncludedKey(string? tablet, int wheelIndex) => $"WheelCycle:{tablet}:{wheelIndex}";

    /// <summary>Where the strip's chosen application is kept. The Touch Strip tab writes it.</summary>
    public static string AppKey(string? tablet, int wheelIndex) => $"WheelApp:{tablet}:{wheelIndex}";

    /// <summary>The pair ids in a stored choice.</summary>
    public static IReadOnlyList<string> ParseIncluded(string? stored) =>
        string.IsNullOrWhiteSpace(stored)
            ? []
            : stored.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// The modes a strip cycles through for <paramref name="app"/>, in the application's own order: the
    /// ones the artist ticked, or the first <see cref="DefaultModeCount"/> when none of this
    /// application's pairs has been chosen (a fresh install, or a choice made under another application).
    /// </summary>
    public static IReadOnlyList<ScrollAppPairPreset> ModesFor(ScrollAppProfile app, string? storedIncluded)
    {
        var included = new HashSet<string>(ParseIncluded(storedIncluded), StringComparer.OrdinalIgnoreCase);
        var chosen = app.WheelPairs.Where(p => included.Contains(p.Id)).ToList();
        return chosen.Count > 0 ? chosen : app.WheelPairs.Take(DefaultModeCount).ToList();
    }

    /// <summary>Whether a pair is in the cycle <see cref="ModesFor"/> would produce.</summary>
    public static bool IsIncluded(ScrollAppProfile app, string? storedIncluded, string pairId) =>
        ModesFor(app, storedIncluded).Any(p => string.Equals(p.Id, pairId, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Which mode the strip is in. <paramref name="slideDown"/> and <paramref name="slideUp"/> are the
    /// bindings as the Touch Strip tab labels them. <c>Inverted</c> is true when the pair is on the strip
    /// the other way up, as left-handed mode leaves it, so stepping on can keep it that way.
    /// </summary>
    public static (int Index, bool Inverted) Locate(
        IReadOnlyList<ScrollAppPairPreset> modes, AuxBinding slideDown, AuxBinding slideUp)
    {
        for (int i = 0; i < modes.Count; i++)
        {
            if (AppScrollPresets.Matches(slideDown, modes[i].Clockwise)
                && AppScrollPresets.Matches(slideUp, modes[i].CounterClockwise))
                return (i, false);
            if (AppScrollPresets.Matches(slideDown, modes[i].CounterClockwise)
                && AppScrollPresets.Matches(slideUp, modes[i].Clockwise))
                return (i, true);
        }
        return (-1, false);
    }

    /// <summary>The index after <paramref name="current"/> (or before it), wrapping. From "not in any
    /// mode" (-1), forwards lands on the first and backwards on the last.</summary>
    public static int NextIndex(int current, int count, bool backwards = false)
    {
        if (count <= 0) return -1;
        if (current < 0) return backwards ? count - 1 : 0;
        return backwards ? (current - 1 + count) % count : (current + 1) % count;
    }
}
