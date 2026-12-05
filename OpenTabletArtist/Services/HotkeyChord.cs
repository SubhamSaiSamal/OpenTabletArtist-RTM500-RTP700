using System;
using System.Collections.Generic;
using Avalonia.Input;

namespace OpenTabletArtist.Services;

/// <summary>
/// A global-hotkey chord (modifiers + a key), portable across the capture UI (Avalonia
/// <see cref="Key"/>/<see cref="KeyModifiers"/>) and Win32 <c>RegisterHotKey</c> (which needs a modifier
/// mask + a virtual-key code). Serialized as an Avalonia <see cref="KeyGesture"/> string so it round-trips
/// cleanly in <c>AppSettings</c>. (#320)
/// </summary>
public sealed record HotkeyChord(KeyModifiers Modifiers, Key Key)
{
    // Win32 RegisterHotKey modifier flags.
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;

    /// <summary>
    /// Human-readable form, e.g. "Ctrl+Alt+9". Built here rather than taken from
    /// <see cref="KeyGesture.ToString"/>, which spells the number row with Avalonia's enum names —
    /// "Ctrl+Alt+D9" for the key printed 9 on the keyboard. Modifier order and key labels match the
    /// capture dialog's chips, so the shortcut you pick is written the same way in the list.
    /// </summary>
    public string Display => DisplayOn(HotkeyPlatform.Current);

    /// <summary><see cref="Display"/> for a named OS. The modifiers are the same four keys everywhere, but
    /// they are not printed the same: Alt is Option on a Mac keyboard, and the Meta key is Win, Cmd or
    /// Super. Pure (the OS is passed in), so every spelling is testable from any machine.</summary>
    public string DisplayOn(HotkeyOs os)
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add(os == HotkeyOs.MacOS ? "Option" : "Alt");
        if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(KeyModifiers.Meta)) parts.Add(MetaLabel(os));
        parts.Add(KeyLabel(Key));
        return string.Join("+", parts);
    }

    /// <summary>What the Meta modifier is called on a keyboard for <paramref name="os"/>.</summary>
    public static string MetaLabel(HotkeyOs os) => os switch
    {
        HotkeyOs.MacOS => "Cmd",
        HotkeyOs.Linux => "Super",
        _ => "Win",
    };

    /// <summary>What a key is printed as on the keyboard. Only the two ranges whose enum names differ
    /// from their legend need translating; the numpad keeps a "Num " prefix because the dialog tells it
    /// apart from the number row by column, and a chord on its own has no column.</summary>
    private static string KeyLabel(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num " + (char)('0' + (key - Key.NumPad0)),
        _ => key.ToString(),
    };

    /// <summary>Stable string for persistence — a <see cref="KeyGesture"/> string, because
    /// <see cref="TryParse"/> reads it back with <see cref="KeyGesture.Parse"/>. Deliberately NOT
    /// <see cref="Display"/>: that one is for people and is free to change.</summary>
    public string Serialize() => new KeyGesture(Key, Modifiers).ToString();

    public static bool TryParse(string? text, out HotkeyChord? chord)
    {
        chord = null;
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            var g = KeyGesture.Parse(text);
            chord = new HotkeyChord(g.KeyModifiers, g.Key);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Win32 modifier mask for RegisterHotKey.</summary>
    public uint Win32Modifiers
    {
        get
        {
            uint m = 0;
            if (Modifiers.HasFlag(KeyModifiers.Alt)) m |= MOD_ALT;
            if (Modifiers.HasFlag(KeyModifiers.Control)) m |= MOD_CONTROL;
            if (Modifiers.HasFlag(KeyModifiers.Shift)) m |= MOD_SHIFT;
            if (Modifiers.HasFlag(KeyModifiers.Meta)) m |= MOD_WIN;
            return m;
        }
    }

    /// <summary>Win32 virtual-key code, or 0 for a key we can't map (letters, digits, numpad, F-keys are
    /// covered — the realistic hotkey set). A chord needs a mapped key and at least one modifier to be
    /// registerable (a bare key would hijack normal typing).</summary>
    public uint Win32VirtualKey => Key switch
    {
        >= Key.A and <= Key.Z => (uint)(0x41 + (Key - Key.A)),
        >= Key.D0 and <= Key.D9 => (uint)(0x30 + (Key - Key.D0)),
        >= Key.NumPad0 and <= Key.NumPad9 => (uint)(0x60 + (Key - Key.NumPad0)),
        >= Key.F1 and <= Key.F24 => (uint)(0x70 + (Key - Key.F1)),
        _ => 0,
    };

    /// <summary>Registerable = a mappable key with at least one modifier (so it can't clobber typing).
    /// The mappable set is the same on every platform (letters, digits, numpad digits, F-keys), so one
    /// answer serves the Win32, Carbon and X11 backends alike.</summary>
    public bool IsRegisterable => Win32VirtualKey != 0 && Win32Modifiers != 0;

    // ── macOS (Carbon RegisterEventHotKey) ───────────────────────────────────────────────────────

    /// <summary>Sentinel for "no macOS key code": 0 is a real key there (the A key).</summary>
    public const uint NoMacKeyCode = uint.MaxValue;

    // ANSI-layout virtual key codes (HIToolbox/Events.h, kVK_ANSI_*). They name physical key positions,
    // which is what a global hotkey wants: the chord stays where the artist's fingers learned it.
    private static readonly uint[] MacLetters =
    [
        0x00, 0x0B, 0x08, 0x02, 0x0E, 0x03, 0x05, 0x04, 0x22, 0x26, 0x28, 0x25, 0x2E, // A–M
        0x2D, 0x1F, 0x23, 0x0C, 0x0F, 0x01, 0x11, 0x20, 0x09, 0x0D, 0x07, 0x10, 0x06, // N–Z
    ];
    private static readonly uint[] MacDigits = [0x1D, 0x12, 0x13, 0x14, 0x15, 0x17, 0x16, 0x1A, 0x1C, 0x19];
    private static readonly uint[] MacNumPad = [0x52, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5B, 0x5C];
    private static readonly uint[] MacFunction =
    [
        0x7A, 0x78, 0x63, 0x76, 0x60, 0x61, 0x62, 0x64, 0x65, 0x6D, 0x67, 0x6F, // F1–F12
        0x69, 0x6B, 0x71, 0x6A, 0x40, 0x4F, 0x50, 0x5A,                         // F13–F20
    ];

    /// <summary>The macOS virtual key code, or <see cref="NoMacKeyCode"/> for a key with none (F21–F24
    /// do not exist on a Mac keyboard).</summary>
    public uint MacKeyCode => Key switch
    {
        >= Key.A and <= Key.Z => MacLetters[Key - Key.A],
        >= Key.D0 and <= Key.D9 => MacDigits[Key - Key.D0],
        >= Key.NumPad0 and <= Key.NumPad9 => MacNumPad[Key - Key.NumPad0],
        >= Key.F1 and <= Key.F20 => MacFunction[Key - Key.F1],
        _ => NoMacKeyCode,
    };

    /// <summary>Carbon modifier mask (cmdKey / shiftKey / optionKey / controlKey).</summary>
    public uint CarbonModifiers
    {
        get
        {
            uint m = 0;
            if (Modifiers.HasFlag(KeyModifiers.Meta)) m |= 0x0100;
            if (Modifiers.HasFlag(KeyModifiers.Shift)) m |= 0x0200;
            if (Modifiers.HasFlag(KeyModifiers.Alt)) m |= 0x0800;
            if (Modifiers.HasFlag(KeyModifiers.Control)) m |= 0x1000;
            return m;
        }
    }

    // ── Linux (X11 XGrabKey) ─────────────────────────────────────────────────────────────────────

    /// <summary>The X11 keysym, or 0 for an unmapped key. Letters use the lower-case keysym, which is the
    /// one <c>XKeysymToKeycode</c> resolves to the key itself rather than to a shifted level.</summary>
    public uint X11Keysym => Key switch
    {
        >= Key.A and <= Key.Z => (uint)(0x61 + (Key - Key.A)),
        >= Key.D0 and <= Key.D9 => (uint)(0x30 + (Key - Key.D0)),
        >= Key.NumPad0 and <= Key.NumPad9 => (uint)(0xFFB0 + (Key - Key.NumPad0)), // XK_KP_0…
        >= Key.F1 and <= Key.F24 => (uint)(0xFFBE + (Key - Key.F1)),               // XK_F1…
        _ => 0,
    };

    /// <summary>X11 modifier mask (ShiftMask / ControlMask / Mod1 = Alt / Mod4 = Super).</summary>
    public uint X11Modifiers
    {
        get
        {
            uint m = 0;
            if (Modifiers.HasFlag(KeyModifiers.Shift)) m |= 0x01;
            if (Modifiers.HasFlag(KeyModifiers.Control)) m |= 0x04;
            if (Modifiers.HasFlag(KeyModifiers.Alt)) m |= 0x08;
            if (Modifiers.HasFlag(KeyModifiers.Meta)) m |= 0x40;
            return m;
        }
    }

    // ── As a tablet-button binding ───────────────────────────────────────────────────────────────

    /// <summary>
    /// This chord as the keystroke an express key or pen button can send, so a button can press a global
    /// shortcut. Null when it cannot be expressed that way: a button binding has no Meta modifier, and the
    /// numpad digits are named differently by the driver on each platform.
    /// </summary>
    public OpenTabletArtist.Domain.AuxCombo? AsButtonCombo()
    {
        if (Modifiers.HasFlag(KeyModifiers.Meta)) return null;
        var name = Key switch
        {
            >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or >= Key.F1 and <= Key.F12 => Key.ToString(),
            _ => null,
        };
        return name is null
            ? null
            : new OpenTabletArtist.Domain.AuxCombo(
                Modifiers.HasFlag(KeyModifiers.Control),
                Modifiers.HasFlag(KeyModifiers.Shift),
                Modifiers.HasFlag(KeyModifiers.Alt),
                name);
    }
}

/// <summary>The platforms a hotkey is spelled differently on.</summary>
public enum HotkeyOs
{
    Windows,
    MacOS,
    Linux,
}

/// <summary>Resolves <see cref="HotkeyOs"/> for the machine the app is running on.</summary>
public static class HotkeyPlatform
{
    /// <summary>The OS this process runs on (anything that is not macOS or Linux reads as Windows, whose
    /// spellings are the long-standing default).</summary>
    public static HotkeyOs Current =>
        OperatingSystem.IsMacOS() ? HotkeyOs.MacOS
        : OperatingSystem.IsLinux() ? HotkeyOs.Linux
        : HotkeyOs.Windows;
}
