using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OpenTabletDriver.Desktop;
using OpenTabletDriver.Desktop.Profiles;
using OpenTabletArtist.Domain;
using OpenTabletArtist.Services;
using Xunit;

namespace OpenTabletArtist.Tests;

public class TouchStripModesTests
{
    private static readonly ScrollAppProfile Krita = AppScrollPresets.FindApp("krita")!;

    [Fact]
    public void ModesFor_DefaultsToTheFirstThree_InTheApplicationsOrder()
    {
        var modes = TouchStripModes.ModesFor(Krita, null);

        Assert.Equal(Krita.WheelPairs.Take(3).Select(p => p.Id), modes.Select(p => p.Id));
    }

    [Fact]
    public void ModesFor_UsesTheArtistsChoice_InTheApplicationsOrder()
    {
        // Stored in the order they were ticked; cycled in the order the tab lists them.
        var modes = TouchStripModes.ModesFor(Krita, "krita-pair-opacity, krita-pair-brush");

        Assert.Equal(["krita-pair-brush", "krita-pair-opacity"], modes.Select(p => p.Id));
        Assert.True(TouchStripModes.IsIncluded(Krita, "krita-pair-opacity,krita-pair-brush", "krita-pair-opacity"));
        Assert.False(TouchStripModes.IsIncluded(Krita, "krita-pair-opacity,krita-pair-brush", "krita-pair-zoom"));
    }

    /// <summary>A choice made while the strip was set to another application names none of this one's
    /// pairs. An empty cycle would make the shortcut do nothing, so the defaults come back.</summary>
    [Fact]
    public void ModesFor_FallsBackToTheDefaults_WhenTheChoiceBelongsToAnotherApplication()
        => Assert.Equal(3, TouchStripModes.ModesFor(Krita, "ps-pair-zoom,ps-pair-brush").Count);

    [Fact]
    public void Locate_FindsTheMode_EitherWayUp()
    {
        var modes = TouchStripModes.ModesFor(Krita, null);
        var zoom = modes[1];

        Assert.Equal((1, false), TouchStripModes.Locate(modes, zoom.Clockwise, zoom.CounterClockwise));
        Assert.Equal((1, true), TouchStripModes.Locate(modes, zoom.CounterClockwise, zoom.Clockwise));
        Assert.Equal((-1, false), TouchStripModes.Locate(modes, AuxBinding.Unbound, AuxBinding.Unbound));
    }

    [Theory]
    [InlineData(0, 3, false, 1)]
    [InlineData(2, 3, false, 0)]   // wraps
    [InlineData(0, 3, true, 2)]    // wraps backwards
    [InlineData(-1, 3, false, 0)]  // from a custom binding: the first mode
    [InlineData(-1, 3, true, 2)]
    [InlineData(0, 1, false, 0)]
    [InlineData(0, 0, false, -1)]
    public void NextIndex_StepsAndWraps(int current, int count, bool backwards, int expected)
        => Assert.Equal(expected, TouchStripModes.NextIndex(current, count, backwards));
}

public class TouchStripModeServiceTests
{
    private const string Tablet = "Huion RTM-500";
    private static readonly ScrollAppProfile Krita = AppScrollPresets.FindApp("krita")!;

    private static Settings WithStrip(ScrollAppPairPreset? mode = null, bool inverted = false, int strips = 1)
    {
        var bindings = new BindingSettings();
        for (int i = 0; i < strips; i++)
        {
            var strip = new WheelBindingSettings();
            if (mode is not null)
            {
                // Slide Down is OTD's counter-clockwise rotation, Slide Up its clockwise one.
                strip.CounterClockwiseRotation = AuxKeyBinding.MakeBinding(inverted ? mode.CounterClockwise : mode.Clockwise);
                strip.ClockwiseRotation = AuxKeyBinding.MakeBinding(inverted ? mode.Clockwise : mode.CounterClockwise);
            }
            bindings.WheelBindings.Add(strip);
        }
        return new Settings
        {
            Profiles = new ProfileCollection
            {
                new Profile { Tablet = Tablet, OutputMode = TestOtd.Output(), BindingSettings = bindings },
            },
        };
    }

    private static (TouchStripModeService Service, FakeSettingsCoordinator Settings, List<string> Messages)
        Open(Settings? settings, Dictionary<string, string>? prefs = null)
    {
        var coordinator = new FakeSettingsCoordinator { CurrentSettings = settings };
        var device = new FakeDeviceData { ActiveTabletName = Tablet };
        prefs ??= new() { [TouchStripModes.AppKey(Tablet, 0)] = "krita" };
        var service = new TouchStripModeService(coordinator, device, key => prefs.GetValueOrDefault(key));
        var messages = new List<string>();
        service.Cycled += messages.Add;
        return (service, coordinator, messages);
    }

    private static (AuxBinding Down, AuxBinding Up) Strip(Settings settings)
    {
        var strip = settings.Profiles[0].BindingSettings.WheelBindings[0];
        return (AuxKeyBinding.ReadBinding(strip.CounterClockwiseRotation) ?? AuxBinding.Unbound,
            AuxKeyBinding.ReadBinding(strip.ClockwiseRotation) ?? AuxBinding.Unbound);
    }

    private static void AssertOn(ScrollAppPairPreset mode, Settings settings, bool inverted = false)
    {
        var (down, up) = Strip(settings);
        Assert.True(AppScrollPresets.Matches(down, inverted ? mode.CounterClockwise : mode.Clockwise), $"slide down is not {mode.Title}");
        Assert.True(AppScrollPresets.Matches(up, inverted ? mode.Clockwise : mode.CounterClockwise), $"slide up is not {mode.Title}");
    }

    [Fact]
    public async Task Cycle_StepsThroughTheModes_AndWraps()
    {
        var settings = WithStrip(Krita.WheelPairs[0]);
        var (service, coordinator, messages) = Open(settings);

        await service.CycleAsync();
        AssertOn(Krita.WheelPairs[1], settings);
        await service.CycleAsync();
        AssertOn(Krita.WheelPairs[2], settings);
        await service.CycleAsync();
        AssertOn(Krita.WheelPairs[0], settings);

        Assert.Equal(3, coordinator.ApplyCalls);
        Assert.Equal(
            Krita.WheelPairs.Skip(1).Take(2).Append(Krita.WheelPairs[0]).Select(p => $"Touch strip: {p.Title}"),
            messages);
    }

    [Fact]
    public async Task Cycle_Backwards_GoesTheOtherWay()
    {
        var settings = WithStrip(Krita.WheelPairs[0]);
        var (service, _, _) = Open(settings);

        await service.CycleAsync(backwards: true);

        AssertOn(Krita.WheelPairs[2], settings);
    }

    [Fact]
    public async Task Cycle_FromACustomBinding_StartsAtTheFirstMode()
    {
        var settings = WithStrip(Krita.WheelPairs[5]); // Frames: not one of the default three
        var (service, _, _) = Open(settings);

        await service.CycleAsync();

        AssertOn(Krita.WheelPairs[0], settings);
    }

    [Fact]
    public async Task Cycle_KeepsToTheModesTheArtistTicked()
    {
        var settings = WithStrip(Krita.WheelPairs[0]);
        var (service, _, _) = Open(settings, new()
        {
            [TouchStripModes.AppKey(Tablet, 0)] = "krita",
            [TouchStripModes.IncludedKey(Tablet, 0)] = "krita-pair-brush,krita-pair-opacity",
        });

        await service.CycleAsync();
        AssertOn(Krita.WheelPairs[3], settings); // Brush Opacity, skipping Zoom and Rotate
        await service.CycleAsync();
        AssertOn(Krita.WheelPairs[0], settings);
    }

    /// <summary>Left-handed mode turned the strip over. Stepping on must not turn it back.</summary>
    [Fact]
    public async Task Cycle_KeepsAnInvertedStripInverted()
    {
        var settings = WithStrip(Krita.WheelPairs[0], inverted: true);
        var (service, _, _) = Open(settings);

        await service.CycleAsync();

        AssertOn(Krita.WheelPairs[1], settings, inverted: true);
    }

    /// <summary>On a custom binding the strip itself cannot say which way up it is; the left-handed record can.</summary>
    [Fact]
    public async Task Cycle_FromACustomBinding_FollowsLeftHandedMode()
    {
        var settings = WithStrip();
        var (service, _, _) = Open(settings, new()
        {
            [TouchStripModes.AppKey(Tablet, 0)] = "krita",
            [LeftHandedFlip.StateKey(Tablet)] = LeftHandedFlip.FormatState(new(180, KeysReversed: true, StripInverted: true)),
        });

        await service.CycleAsync();

        AssertOn(Krita.WheelPairs[0], settings, inverted: true);
    }

    /// <summary>With no application chosen on the tab, the one the bindings belong to is used.</summary>
    [Fact]
    public async Task Cycle_WorksOutTheApplicationFromTheBindings()
    {
        var photoshop = AppScrollPresets.FindApp("photoshop")!;
        // A pair no other application shares, so there is only one application it can mean.
        var own = photoshop.WheelPairs.First(p => AppScrollPresets.DetectAppKey(p.Clockwise, p.CounterClockwise) == "photoshop");
        var settings = WithStrip(own);
        var (service, _, messages) = Open(settings, new());

        await service.CycleAsync();

        var modes = TouchStripModes.ModesFor(photoshop, null);
        var expected = modes[TouchStripModes.NextIndex(TouchStripModes.Locate(modes, own.Clockwise, own.CounterClockwise).Index, modes.Count)];
        AssertOn(expected, settings);
        Assert.Equal($"Touch strip: {expected.Title}", messages.Single());
    }

    [Fact]
    public async Task Cycle_OnlyTouchesTheFirstStrip()
    {
        var settings = WithStrip(Krita.WheelPairs[0], strips: 2);
        var (service, _, _) = Open(settings);

        await service.CycleAsync();

        var second = settings.Profiles[0].BindingSettings.WheelBindings[1];
        Assert.True(AppScrollPresets.Matches(AuxKeyBinding.ReadBinding(second.CounterClockwiseRotation)!, Krita.WheelPairs[0].Clockwise));
    }

    /// <summary>The tab's master switch emptied the bindings on purpose. The shortcut must not refill them.</summary>
    [Fact]
    public async Task Cycle_LeavesASwitchedOffStripAlone()
    {
        var settings = WithStrip();
        var (service, coordinator, messages) = Open(settings, new() { [$"WheelEnabled:{Tablet}"] = "false" });

        await service.CycleAsync();

        Assert.Equal(0, coordinator.ApplyCalls);
        Assert.Null(settings.Profiles[0].BindingSettings.WheelBindings[0].ClockwiseRotation);
        Assert.Equal("Touch strip is switched off", messages.Single());
    }

    [Fact]
    public async Task Cycle_SaysWhy_WhenThereIsNothingToCycle()
    {
        var (noSettings, _, noSettingsMessages) = Open(null);
        await noSettings.CycleAsync();
        Assert.Equal("No settings loaded yet", noSettingsMessages.Single());

        var (noStrip, coordinator, noStripMessages) = Open(WithStrip(strips: 0));
        await noStrip.CycleAsync();
        Assert.Equal($"{Tablet} has no touch strip", noStripMessages.Single());
        Assert.Equal(0, coordinator.ApplyCalls);
    }

    [Fact]
    public async Task Cycle_SaysSo_WhenTheDaemonDoesNotTakeTheChange()
    {
        var (service, coordinator, messages) = Open(WithStrip(Krita.WheelPairs[0]));
        coordinator.DaemonAccepts = false;

        await service.CycleAsync();

        Assert.StartsWith("Couldn't change the touch strip", messages.Single());
    }
}
