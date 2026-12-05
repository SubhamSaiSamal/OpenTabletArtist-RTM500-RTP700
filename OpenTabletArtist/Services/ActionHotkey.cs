using System;
using System.Threading.Tasks;
using Avalonia.Input;

namespace OpenTabletArtist.Services;

/// <summary>One global shortcut bound to one app action (an interface so the pages that show it are
/// testable without a hotkey backend or disk).</summary>
public interface IActionHotkey
{
    HotkeyChord? GetChord();
    HotkeySetResult SetHotkey(HotkeyChord chord);
    void ClearHotkey();
}

/// <summary>
/// A single global shortcut that runs a callback: the general form of <see cref="MonitorCycleHotkeys"/>,
/// for actions that need no second direction. Registers on the shared <see cref="GlobalHotkeyService"/>,
/// persists the chord in <see cref="AppSettings"/>, and on dispose drops only its own registration (the
/// shell owns the shared service). UI-thread only.
/// </summary>
/// <remarks>
/// The chord is kept under <see cref="KeyPrefix"/>, not under the <c>Hotkey:</c> prefix the preset
/// shortcuts use. That prefix is reconciled against the presets on disk, and anything under it without a
/// preset of the same name is deleted as an orphan; an action is not a preset and must not be mistaken
/// for one that has gone.
/// </remarks>
public sealed class ActionHotkey : IActionHotkey, IDisposable
{
    public const string KeyPrefix = "ActionHotkey:";

    private readonly GlobalHotkeyService _hotkeys;
    private readonly string _mapKey;
    private readonly Action _pressed;
    private int _id;

    /// <summary>Called with a chord just before it is registered, so a registration this app made on its
    /// own (the monitor hotkey's backwards variant) can let go of it first.</summary>
    public Action<HotkeyChord>? ChordClaimed { get; set; }

    /// <param name="name">The action's stable name, the part of the settings key after the prefix.</param>
    /// <param name="pressed">Run on the UI thread when the chord fires.</param>
    public ActionHotkey(GlobalHotkeyService hotkeys, string name, Action pressed)
    {
        _hotkeys = hotkeys;
        _mapKey = KeyPrefix + name;
        _pressed = pressed;
        _hotkeys.HotkeyPressed += OnHotkeyPressed;
    }

    /// <summary>Register the persisted chord, if there is one. Separate from construction so the owner
    /// can set <see cref="ChordClaimed"/> first.</summary>
    public void RegisterPersisted()
    {
        if (_id != 0 || GetChord() is not { IsRegisterable: true } chord) return;
        ChordClaimed?.Invoke(chord);
        _id = _hotkeys.TryRegister(chord);
    }

    public HotkeyChord? GetChord()
        => HotkeyChord.TryParse(AppSettings.Get(_mapKey), out var c) ? c : null;

    public HotkeySetResult SetHotkey(HotkeyChord chord)
    {
        if (!chord.IsRegisterable) return HotkeySetResult.Invalid;
        Unregister();
        ChordClaimed?.Invoke(chord);
        int id = _hotkeys.TryRegister(chord);
        if (id == 0)
        {
            RegisterPersisted(); // the old chord, if any, is still the one in force
            return HotkeySetResult.Conflict;
        }
        _id = id;
        AppSettings.Set(_mapKey, chord.Serialize());
        return HotkeySetResult.Ok;
    }

    public void ClearHotkey()
    {
        Unregister();
        AppSettings.Remove(_mapKey);
    }

    private void Unregister()
    {
        if (_id == 0) return;
        _hotkeys.Unregister(_id);
        _id = 0;
    }

    private void OnHotkeyPressed(int id)
    {
        if (id != 0 && id == _id) _pressed();
    }

    public void Dispose()
    {
        _hotkeys.HotkeyPressed -= OnHotkeyPressed;
        Unregister();
    }
}

/// <summary>What the Touch Strip tab and the Hotkeys page need from the "cycle touch strip mode"
/// shortcut (an interface so both are testable without a hotkey backend).</summary>
public interface ITouchStripCycle
{
    /// <summary>The assigned chord, or null.</summary>
    HotkeyChord? Chord { get; }

    /// <summary>Raised when the chord is assigned, changed or cleared, from either page.</summary>
    event Action? Changed;

    /// <summary>Ask the artist for a chord and assign it. Returns the chord now in force.</summary>
    Task<HotkeyChord?> AssignShortcutAsync();

    /// <summary>The chord, assigning a default one if there is none. Null when no default could be
    /// registered (every candidate is taken, or hotkeys are unavailable here).</summary>
    HotkeyChord? EnsureShortcut();

    void ClearShortcut();
}

/// <summary>
/// Owns the "cycle touch strip mode" shortcut: the capture dialog, the conflict messages, and a default
/// chord for the one-click "put it on this button" path.
/// </summary>
public sealed class TouchStripCycleController : ITouchStripCycle
{
    private readonly IActionHotkey _hotkey;
    private readonly IDialogService _dialogs;

    public TouchStripCycleController(IActionHotkey hotkey, IDialogService dialogs)
    {
        _hotkey = hotkey;
        _dialogs = dialogs;
    }

    public HotkeyChord? Chord => _hotkey.GetChord();

    public event Action? Changed;

    /// <summary>
    /// Chords tried, in order, when a button is given the action before a shortcut exists. Three
    /// modifiers and a high function key: nothing an application is likely to use, and a tablet button
    /// presses them as easily as one key. The order is the one they are tried in, so the first free one
    /// wins.
    /// </summary>
    internal static readonly HotkeyChord[] DefaultChords =
    [
        new(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.F12),
        new(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.F11),
        new(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.F10),
        new(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.F9),
    ];

    public async Task<HotkeyChord?> AssignShortcutAsync()
    {
        var chord = await _dialogs.ShowHotkeyCaptureAsync(_hotkey.GetChord());
        if (chord == null) return _hotkey.GetChord();

        switch (_hotkey.SetHotkey(chord))
        {
            case HotkeySetResult.Conflict:
                await _dialogs.ShowMessageAsync("Hotkey in use",
                    $"\"{chord.Display}\" couldn't be registered. It is probably in use by another application or another shortcut here. Pick a different combination.");
                break;
            case HotkeySetResult.Invalid:
                await _dialogs.ShowMessageAsync("Hotkey not usable",
                    "Use at least one modifier plus a letter, digit, or F-key.");
                break;
        }
        Changed?.Invoke();
        return _hotkey.GetChord();
    }

    public HotkeyChord? EnsureShortcut()
    {
        if (_hotkey.GetChord() is { } existing) return existing;
        foreach (var candidate in DefaultChords)
        {
            if (_hotkey.SetHotkey(candidate) != HotkeySetResult.Ok) continue;
            Changed?.Invoke();
            return candidate;
        }
        return null;
    }

    public void ClearShortcut()
    {
        _hotkey.ClearHotkey();
        Changed?.Invoke();
    }
}
