using System.Collections.Generic;
using OpenTabletArtist.Domain;
using Xunit;

namespace OpenTabletArtist.Tests;

public class AppAutoSwitchRulesTests
{
    [Theory]
    // What the artist typed, and a name the OS gives the application.
    [InlineData("krita", "krita")]
    [InlineData("Krita", "krita.exe")]
    [InlineData("krita.exe", "Krita")]
    [InlineData("krita", "org.kde.krita")]                 // macOS bundle identifier / X11 class
    [InlineData("photoshop", "Adobe Photoshop 2025")]      // macOS display name
    [InlineData("Photoshop", "Photoshop")]                 // Windows process name
    [InlineData("clip studio paint", "CLIPStudioPaint")]   // Windows process name, no spaces
    [InlineData("Clip Studio Paint", "CLIP STUDIO PAINT")]
    [InlineData("Blender.app", "Blender")]
    public void Matches_TheWaysAnApplicationIsNamed(string rule, string appName)
        => Assert.True(AppAutoSwitchRules.Matches(rule, appName));

    [Theory]
    [InlineData("code", "Xcode")]            // whole words, not substrings
    [InlineData("paint", "mspaintbrush")]
    [InlineData("krita", "Photoshop")]
    [InlineData("", "krita")]
    [InlineData("krita", "")]
    [InlineData("adobe photoshop elements", "Adobe Photoshop")] // the rule says more than the name does
    public void Matches_DoesNotGuess(string rule, string appName)
        => Assert.False(AppAutoSwitchRules.Matches(rule, appName));

    [Fact]
    public void ParseList_TakesWhatPeopleType_AndDropsRepeats()
    {
        Assert.Equal(new[] { "krita", "Photoshop", "Clip Studio Paint" },
            AppAutoSwitchRules.ParseList(" krita, Photoshop ;Clip Studio Paint,, KRITA.exe "));
        Assert.Empty(AppAutoSwitchRules.ParseList(null));
        Assert.Empty(AppAutoSwitchRules.ParseList(" , ; "));
    }

    [Fact]
    public void StoredList_RoundTrips_NamesContainingCommasAside()
    {
        var names = new[] { "krita", "Adobe Photoshop 2025" };
        Assert.Equal(names, AppAutoSwitchRules.ParseList(AppAutoSwitchRules.FormatStored(names)));
    }

    [Fact]
    public void Match_ReturnsThePresetWhoseRuleNamesTheApp()
    {
        var rules = new List<(string, IReadOnlyList<string>)>
        {
            ("Painting", new[] { "krita", "clip studio paint" }),
            ("Retouch", new[] { "photoshop" }),
        };

        Assert.Equal("Retouch", AppAutoSwitchRules.Match(rules, ["Adobe Photoshop 2025", "com.adobe.Photoshop"]));
        Assert.Equal("Painting", AppAutoSwitchRules.Match(rules, ["krita"]));
        Assert.Null(AppAutoSwitchRules.Match(rules, ["Finder", "com.apple.finder"]));
    }

    [Fact]
    public void PredefinedApps_IncludeCommonCreativeApps_WithUniqueMatchableRules()
    {
        var apps = AppAutoSwitchRules.PredefinedApps;

        Assert.Contains(apps, a => a.DisplayName == "Krita");
        Assert.Contains(apps, a => a.DisplayName == "Photoshop");
        Assert.Contains(apps, a => a.DisplayName == "Clip Studio Paint");
        Assert.Contains(apps, a => a.DisplayName == "Blender");
        Assert.Contains(apps, a => a.DisplayName == "GIMP");
        Assert.Contains(apps, a => a.DisplayName == "Aseprite");
        Assert.Contains(apps, a => a.DisplayName == "Figma");

        var seen = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (var app in apps)
        {
            Assert.False(string.IsNullOrWhiteSpace(app.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(app.RuleName));
            Assert.False(string.IsNullOrWhiteSpace(app.Description));
            Assert.True(seen.Add(AppAutoSwitchRules.Normalize(app.RuleName)));
            Assert.True(AppAutoSwitchRules.Matches(app.RuleName, app.RuleName));
        }
    }
}

public class AutoSwitchDeciderTests
{
    private static readonly (int, string) Krita = (100, "krita");
    private static readonly (int, string) Browser = (200, "firefox");

    [Fact]
    public void LoadsOnceTheFocusHasSettled_AndOnlyOnce()
    {
        var decider = new AutoSwitchDecider();

        Assert.Null(decider.Observe(Krita, false, "Painting", null));               // just arrived
        Assert.Equal("Painting", decider.Observe(Krita, false, "Painting", null));  // still there: load
        Assert.Null(decider.Observe(Krita, false, "Painting", null));               // one focus, one attempt
        Assert.Null(decider.Observe(Krita, false, "Painting", null));
    }

    /// <summary>Alt-tabbing past an application must not load its preset.</summary>
    [Fact]
    public void AFocusThatDoesNotLast_LoadsNothing()
    {
        var decider = new AutoSwitchDecider();

        Assert.Null(decider.Observe(Krita, false, "Painting", null));
        Assert.Null(decider.Observe(Browser, false, null, null));
        Assert.Null(decider.Observe(Krita, false, "Painting", null)); // arrived again; not settled yet
    }

    [Fact]
    public void DoesNotReloadThePresetAlreadyLoaded()
    {
        var decider = new AutoSwitchDecider();

        decider.Observe(Krita, false, "Painting", "painting");
        Assert.Null(decider.Observe(Krita, false, "Painting", "painting")); // names compare as the file system does
    }

    /// <summary>The artist loads another preset by hand while still in the application: that choice
    /// stands until they leave and come back.</summary>
    [Fact]
    public void AManualLoadWhileFocused_IsLeftAlone_UntilTheNextArrival()
    {
        var decider = new AutoSwitchDecider();
        decider.Observe(Krita, false, "Painting", null);
        Assert.Equal("Painting", decider.Observe(Krita, false, "Painting", null));

        Assert.Null(decider.Observe(Krita, false, "Painting", "Sketch")); // loaded "Sketch" by hotkey

        decider.Observe(Browser, false, null, "Sketch");
        decider.Observe(Krita, false, "Painting", "Sketch");
        Assert.Equal("Painting", decider.Observe(Krita, false, "Painting", "Sketch"));
    }

    [Fact]
    public void NeverActsOnItsOwnWindow_OrOnAnAppWithNoRule()
    {
        var decider = new AutoSwitchDecider();
        var self = (1, "OpenTabletArtist");

        decider.Observe(self, true, null, null);
        Assert.Null(decider.Observe(self, true, null, null));
        decider.Observe(Browser, false, null, "Painting");
        Assert.Null(decider.Observe(Browser, false, null, "Painting")); // no rule: the last preset stays
    }

    /// <summary>A desktop that cannot name the focused window for a moment must not make the next poll
    /// look like a fresh arrival and load the preset a second time.</summary>
    [Fact]
    public void AnUnknownFocus_IsNotADeparture()
    {
        var decider = new AutoSwitchDecider();
        decider.Observe(Krita, false, "Painting", null);
        Assert.Equal("Painting", decider.Observe(Krita, false, "Painting", null));

        Assert.Null(decider.Observe(null, false, null, "Sketch"));
        Assert.Null(decider.Observe(Krita, false, "Painting", "Sketch"));
    }
}
