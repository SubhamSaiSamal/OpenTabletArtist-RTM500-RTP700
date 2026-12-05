using System;
using System.Linq;
using System.Threading.Tasks;
using OpenTabletArtist.Domain;

namespace OpenTabletArtist.Services;

/// <summary>
/// Steps the active tablet's touch strip to its next mode (Brush Size → Canvas Zoom → Rotate Canvas → …),
/// like the centre button of a Wacom Touch Ring. Driven by a global shortcut, which an express key or pen
/// button can be bound to press.
/// </summary>
/// <remarks>
/// A mode is a pair of bindings, so "changing mode" is rewriting the strip's two slide bindings and
/// applying the settings, the same path <see cref="MonitorCycleService"/> takes for a display. Nothing is
/// saved: like every other edit, the new mode lives in the workspace until the artist saves.
/// UI-thread only.
/// </remarks>
public sealed class TouchStripModeService
{
    private readonly ISettingsCoordinator _settings;
    private readonly IDeviceData _device;
    private readonly Func<string, string?> _readPreference;

    /// <summary>Fired after each attempt with a short message for the toast: the new mode, or why nothing
    /// changed.</summary>
    public event Action<string>? Cycled;

    public TouchStripModeService(ISettingsCoordinator settings, IDeviceData device,
        Func<string, string?>? readPreference = null)
    {
        _settings = settings;
        _device = device;
        _readPreference = readPreference ?? AppSettings.Get;
    }

    /// <summary>Move the first strip of the active tablet to its next mode, or with
    /// <paramref name="backwards"/> the previous one.</summary>
    public async Task CycleAsync(bool backwards = false)
    {
        var settings = _settings.CurrentSettings;
        if (settings == null) { Cycled?.Invoke("No settings loaded yet"); return; }

        var tabletName = _device.ActiveTabletName ?? _device.DetectedTablets.FirstOrDefault()?.Name;
        if (string.IsNullOrEmpty(tabletName)) { Cycled?.Invoke("No active tablet"); return; }

        var profile = settings.Profiles.FirstOrDefault(p => p.Tablet == tabletName);
        var wheels = profile?.BindingSettings?.WheelBindings;
        if (wheels is null || wheels.Count == 0)
        {
            Cycled?.Invoke($"{tabletName} has no touch strip");
            return;
        }

        // The Touch Strip tab's master switch stashes the bindings and writes empty ones. Writing a mode
        // over that would switch the strip back on behind the artist's back.
        if (_readPreference($"WheelEnabled:{tabletName}") == "false")
        {
            Cycled?.Invoke("Touch strip is switched off");
            return;
        }

        const int wheelIndex = 0;
        var wheel = wheels[wheelIndex];

        // Physical "Slide Down" is OTD's counter-clockwise rotation and "Slide Up" its clockwise one; the
        // Touch Strip tab reads and writes them the same way round.
        var slideDown = AuxKeyBinding.ReadBinding(wheel.CounterClockwiseRotation) ?? AuxBinding.Unbound;
        var slideUp = AuxKeyBinding.ReadBinding(wheel.ClockwiseRotation) ?? AuxBinding.Unbound;

        var app = AppScrollPresets.FindApp(_readPreference(TouchStripModes.AppKey(tabletName, wheelIndex)))
                  ?? AppScrollPresets.FindApp(AppScrollPresets.DetectAppKey(slideDown, slideUp))
                  ?? AppScrollPresets.Apps[0];
        var modes = TouchStripModes.ModesFor(app, _readPreference(TouchStripModes.IncludedKey(tabletName, wheelIndex)));
        if (modes.Count == 0) { Cycled?.Invoke("No touch strip modes to cycle"); return; }

        var (current, inverted) = TouchStripModes.Locate(modes, slideDown, slideUp);
        if (current < 0)
            // Not on any of the modes, so the bindings cannot say which way up the strip is. Left-handed
            // mode can: it records that it turned the strip over.
            inverted = LeftHandedFlip.ParseState(_readPreference(LeftHandedFlip.StateKey(tabletName)))
                is { StripInverted: true };

        var next = modes[TouchStripModes.NextIndex(current, modes.Count, backwards)];
        var down = AuxKeyBinding.MakeBinding(inverted ? next.CounterClockwise : next.Clockwise);
        var up = AuxKeyBinding.MakeBinding(inverted ? next.Clockwise : next.CounterClockwise);
        wheel.CounterClockwiseRotation = down;
        wheel.ClockwiseRotation = up;

        var outcome = await _settings.ApplySettingsAsync(settings);
        Cycled?.Invoke(outcome.IsLive
            ? $"Touch strip: {next.Title}"
            : $"Couldn't change the touch strip to {next.Title}");
    }
}
