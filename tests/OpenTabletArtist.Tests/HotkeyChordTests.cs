using Avalonia.Input;
using OpenTabletArtist.Services;
using Xunit;

namespace OpenTabletArtist.Tests;

public class HotkeyChordTests
{
    [Fact]
    public void Win32VirtualKey_MapsCommonRanges()
    {
        Assert.Equal(0x41u, new HotkeyChord(KeyModifiers.Control, Key.A).Win32VirtualKey);   // 'A'
        Assert.Equal(0x5Au, new HotkeyChord(KeyModifiers.Control, Key.Z).Win32VirtualKey);   // 'Z'
        Assert.Equal(0x31u, new HotkeyChord(KeyModifiers.Control, Key.D1).Win32VirtualKey);  // '1'
        Assert.Equal(0x60u, new HotkeyChord(KeyModifiers.Control, Key.NumPad0).Win32VirtualKey);
        Assert.Equal(0x70u, new HotkeyChord(KeyModifiers.Control, Key.F1).Win32VirtualKey);
    }

    [Fact]
    public void Win32Modifiers_CombinesFlags()
    {
        // MOD_ALT(1) | MOD_CONTROL(2) | MOD_SHIFT(4) | MOD_WIN(8)
        Assert.Equal(0x3u, new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt, Key.D1).Win32Modifiers);
        Assert.Equal(0xFu, new HotkeyChord(
            KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta, Key.A).Win32Modifiers);
    }

    [Fact]
    public void IsRegisterable_RequiresModifierAndMappedKey()
    {
        Assert.True(new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt, Key.D1).IsRegisterable);
        Assert.False(new HotkeyChord(KeyModifiers.None, Key.D1).IsRegisterable);          // no modifier
        Assert.False(new HotkeyChord(KeyModifiers.Control, Key.Space).IsRegisterable);    // unmapped key
    }

    [Fact]
    public void Serialize_RoundTrips()
    {
        var chord = new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt, Key.D1);
        Assert.True(HotkeyChord.TryParse(chord.Serialize(), out var parsed));
        Assert.Equal(chord.Win32VirtualKey, parsed!.Win32VirtualKey);
        Assert.Equal(chord.Win32Modifiers, parsed.Win32Modifiers);
    }

    [Fact]
    public void TryParse_Garbage_ReturnsFalse()
    {
        Assert.False(HotkeyChord.TryParse("", out _));
        Assert.False(HotkeyChord.TryParse("not a chord!!", out _));
    }

    /// <summary>The number row is printed 0-9, not D0-D9 — KeyGesture's spelling used to leak to the
    /// Hotkeys list as "Ctrl+Alt+D9".</summary>
    [Theory]
    [InlineData(Key.D9, "Ctrl+Alt+9")]
    [InlineData(Key.D0, "Ctrl+Alt+0")]
    [InlineData(Key.A, "Ctrl+Alt+A")]
    [InlineData(Key.F5, "Ctrl+Alt+F5")]
    [InlineData(Key.NumPad9, "Ctrl+Alt+Num 9")]
    public void Display_UsesTheLabelPrintedOnTheKey(Key key, string expected)
    {
        var chord = new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt, key);

        // Named for one OS: Alt is printed "Option" on a Mac keyboard.
        Assert.Equal(expected, chord.DisplayOn(HotkeyOs.Windows));
    }

    /// <summary>Same modifier order as the capture dialog's chips, so a chord reads the same way in
    /// both places.</summary>
    [Fact]
    public void Display_OrdersModifiersCtrlAltShiftWin()
    {
        var chord = new HotkeyChord(
            KeyModifiers.Meta | KeyModifiers.Shift | KeyModifiers.Alt | KeyModifiers.Control, Key.D1);

        Assert.Equal("Ctrl+Alt+Shift+Win+1", chord.DisplayOn(HotkeyOs.Windows));
    }

    /// <summary>The same four modifier keys are printed differently on each platform's keyboard.</summary>
    [Theory]
    [InlineData(HotkeyOs.Windows, "Ctrl+Alt+Shift+Win+1")]
    [InlineData(HotkeyOs.MacOS, "Ctrl+Option+Shift+Cmd+1")]
    [InlineData(HotkeyOs.Linux, "Ctrl+Alt+Shift+Super+1")]
    public void DisplayOn_SpellsModifiersForThePlatform(HotkeyOs os, string expected)
    {
        var chord = new HotkeyChord(
            KeyModifiers.Meta | KeyModifiers.Shift | KeyModifiers.Alt | KeyModifiers.Control, Key.D1);

        Assert.Equal(expected, chord.DisplayOn(os));
    }

    [Fact]
    public void MacKeyCode_MapsPhysicalKeyPositions()
    {
        // kVK_ANSI_* from HIToolbox/Events.h. The letters are not in alphabetical order there, which is
        // why a table and not arithmetic, and why the table is worth pinning.
        Assert.Equal(0x00u, new HotkeyChord(KeyModifiers.Control, Key.A).MacKeyCode);
        Assert.Equal(0x0Bu, new HotkeyChord(KeyModifiers.Control, Key.B).MacKeyCode);
        Assert.Equal(0x06u, new HotkeyChord(KeyModifiers.Control, Key.Z).MacKeyCode);
        Assert.Equal(0x1Du, new HotkeyChord(KeyModifiers.Control, Key.D0).MacKeyCode);
        Assert.Equal(0x12u, new HotkeyChord(KeyModifiers.Control, Key.D1).MacKeyCode);
        Assert.Equal(0x17u, new HotkeyChord(KeyModifiers.Control, Key.D5).MacKeyCode);
        Assert.Equal(0x16u, new HotkeyChord(KeyModifiers.Control, Key.D6).MacKeyCode);
        Assert.Equal(0x7Au, new HotkeyChord(KeyModifiers.Control, Key.F1).MacKeyCode);
        Assert.Equal(0x6Fu, new HotkeyChord(KeyModifiers.Control, Key.F12).MacKeyCode);
        Assert.Equal(0x52u, new HotkeyChord(KeyModifiers.Control, Key.NumPad0).MacKeyCode);
    }

    [Fact]
    public void MacKeyCode_DistinguishesTheAKeyFromNoKey()
    {
        // 0 is a real key code on macOS (A), so "unmapped" needs a sentinel of its own.
        Assert.Equal(HotkeyChord.NoMacKeyCode, new HotkeyChord(KeyModifiers.Control, Key.F24).MacKeyCode);
        Assert.Equal(HotkeyChord.NoMacKeyCode, new HotkeyChord(KeyModifiers.Control, Key.Space).MacKeyCode);
    }

    [Fact]
    public void CarbonModifiers_CombinesFlags()
    {
        Assert.Equal(0x0100u, new HotkeyChord(KeyModifiers.Meta, Key.A).CarbonModifiers);
        Assert.Equal(0x1000u | 0x0800u | 0x0200u,
            new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.A).CarbonModifiers);
    }

    [Fact]
    public void X11_MapsKeysymsAndModifierMasks()
    {
        Assert.Equal(0x61u, new HotkeyChord(KeyModifiers.Control, Key.A).X11Keysym);     // XK_a
        Assert.Equal(0x39u, new HotkeyChord(KeyModifiers.Control, Key.D9).X11Keysym);    // XK_9
        Assert.Equal(0xFFBEu, new HotkeyChord(KeyModifiers.Control, Key.F1).X11Keysym);  // XK_F1
        Assert.Equal(0xFFC9u, new HotkeyChord(KeyModifiers.Control, Key.F12).X11Keysym); // XK_F12
        Assert.Equal(0xFFB0u, new HotkeyChord(KeyModifiers.Control, Key.NumPad0).X11Keysym);
        Assert.Equal(0u, new HotkeyChord(KeyModifiers.Control, Key.Space).X11Keysym);

        // ShiftMask | ControlMask | Mod1Mask (Alt) | Mod4Mask (Super)
        Assert.Equal(0x01u | 0x04u | 0x08u | 0x40u, new HotkeyChord(
            KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta, Key.A).X11Modifiers);
    }

    [Fact]
    public void AsButtonCombo_IsTheKeystrokeATabletButtonCanSend()
    {
        var combo = new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.F12).AsButtonCombo();

        Assert.NotNull(combo);
        Assert.True(combo!.Ctrl && combo.Alt && combo.Shift);
        Assert.Equal("F12", combo.Key);
        // Digits are stored under the driver's own name for them.
        Assert.Equal("D7", new HotkeyChord(KeyModifiers.Control, Key.D7).AsButtonCombo()!.Key);
    }

    [Fact]
    public void AsButtonCombo_IsNullForWhatAButtonCannotPress()
    {
        // A button binding has no Meta modifier, and the numpad and F13+ are not in its key list.
        Assert.Null(new HotkeyChord(KeyModifiers.Meta | KeyModifiers.Control, Key.A).AsButtonCombo());
        Assert.Null(new HotkeyChord(KeyModifiers.Control, Key.NumPad1).AsButtonCombo());
        Assert.Null(new HotkeyChord(KeyModifiers.Control, Key.F13).AsButtonCombo());
    }

    [Theory]
    [InlineData(false, null, null, HotkeyAvailability.Available)]      // Windows / macOS
    [InlineData(true, "x11", null, HotkeyAvailability.Available)]
    [InlineData(true, "wayland", null, HotkeyAvailability.Limited)]
    [InlineData(true, "Wayland", null, HotkeyAvailability.Limited)]
    [InlineData(true, null, "wayland-0", HotkeyAvailability.Limited)]  // session type unset, socket present
    public void SessionAvailability_ReportsWaylandAsLimited(
        bool isLinux, string? sessionType, string? waylandDisplay, HotkeyAvailability expected)
        => Assert.Equal(expected, GlobalHotkeyService.SessionAvailability(isLinux, sessionType, waylandDisplay));

    /// <summary>Display is for people and Serialize is for the settings file; decoupling them is the
    /// whole point, so a friendlier Display must not have changed what is written to disk.</summary>
    [Fact]
    public void Serialize_IsUnaffectedByTheDisplayFormat()
    {
        var chord = new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt, Key.D9);

        Assert.Equal("Ctrl+Alt+D9", chord.Serialize());
        Assert.Equal("Ctrl+Alt+9", chord.DisplayOn(HotkeyOs.Windows));

        // ...and what was already on disk still reads back.
        Assert.True(HotkeyChord.TryParse("Ctrl+Alt+D9", out var parsed));
        Assert.Equal(Key.D9, parsed!.Key);
    }

    [Fact]
    public void TheMonitorBackChord_IsTheSameChordWithShift()
    {
        var chord = new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt, Key.M);

        Assert.Equal(new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.M),
            MonitorCycleHotkeys.BackChord(chord));
    }

    [Fact]
    public void ThePresetChordThatCollidesWithTheBackChord_IsRecognisedAsTheMonitorHotkeys()
    {
        var monitor = new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt, Key.M);
        var shifted = new HotkeyChord(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, Key.M);

        Assert.True(MonitorCycleHotkeys.OwnsBackChord(monitor, shifted));
        Assert.False(MonitorCycleHotkeys.OwnsBackChord(monitor, monitor));   // the forward chord is asked for by name
        Assert.False(MonitorCycleHotkeys.OwnsBackChord(monitor, shifted with { Key = Key.N }));
        Assert.False(MonitorCycleHotkeys.OwnsBackChord(null, shifted));      // no monitor hotkey, nothing to release
    }

    [Fact]
    public void AChordThatAlreadyHoldsShift_HasNoBackChord() =>
        Assert.Null(MonitorCycleHotkeys.BackChord(new HotkeyChord(KeyModifiers.Control | KeyModifiers.Shift, Key.M)));
}
