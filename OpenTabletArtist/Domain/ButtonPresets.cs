using System;
using System.Collections.Generic;
using OpenTabletDriver.Desktop.Reflection;

namespace OpenTabletArtist.Domain;

/// <summary>A preset pack assigning shortcuts to a tablet's express keys (Button 1–4+).</summary>
public sealed record TabletButtonPreset(
    string Id,
    string Title,
    string Category,
    string Description,
    IReadOnlyList<AuxBinding> Buttons);

/// <summary>One slot in a pen barrel-button preset: either the native Adaptive Barrel Switch or a shortcut.</summary>
public sealed record PenPresetSlot(bool UseDefaultAction, AuxBinding? Shortcut = null)
{
    public static PenPresetSlot Default() => new(true);
    public static PenPresetSlot Key(string key, bool ctrl = false, bool shift = false, bool alt = false) =>
        new(false, new AuxBinding(AuxKind.Keyboard, new AuxCombo(ctrl, shift, alt, key),
            AuxKeyBinding.None, AuxKeyBinding.None));
}

/// <summary>A preset pack for pen barrel buttons (Drawing Standard, Windows Ink Native, Browser &amp; Desktop).</summary>
public sealed record PenButtonPreset(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<PenPresetSlot> Slots);

/// <summary>Curated default preset packs for tablet express keys and pen barrel buttons.</summary>
public static class ButtonPresets
{
    private static AuxBinding Key(string key, bool ctrl = false, bool shift = false, bool alt = false) =>
        new(AuxKind.Keyboard, new AuxCombo(ctrl, shift, alt, key), AuxKeyBinding.None, AuxKeyBinding.None);

    public static IReadOnlyList<TabletButtonPreset> TabletPresets { get; } =
    [
        new("tab-krita", "Krita", "Drawing",
            "B1: Undo (Ctrl + Z) · B2: Redo (Ctrl + Shift + Z) · B3: Pan (Space) · B4: Eraser (E)",
            [Key("Z", ctrl: true), Key("Z", ctrl: true, shift: true), Key("Space"), Key("E")]),
        new("tab-krita-color", "Krita: Erase + Color", "Drawing",
            "B1: Eraser (E) · B2: Color Selector (Shift + I) · B3: Undo (Ctrl + Z) · B4: Pan (Space)",
            [Key("E"), Key("I", shift: true), Key("Z", ctrl: true), Key("Space")]),
        new("tab-photoshop", "Photoshop", "Drawing",
            "B1: Undo (Ctrl + Z) · B2: Eyedropper (Alt) · B3: Pan (Space) · B4: Eraser (E)",
            [Key("Z", ctrl: true), new(AuxKind.Keyboard, new AuxCombo(false, false, true, AuxKeyBinding.None), AuxKeyBinding.None, AuxKeyBinding.None), Key("Space"), Key("E")]),
        new("tab-csp", "Clip Studio", "Drawing",
            "B1: Undo (Ctrl + Z) · B2: Redo (Ctrl + Y) · B3: Pan (Space) · B4: Eraser (E)",
            [Key("Z", ctrl: true), Key("Y", ctrl: true), Key("Space"), Key("E")]),
        new("tab-brush", "Brush & Tools", "Drawing",
            "B1: Undo (Ctrl + Z) · B2: Brush - ([) · B3: Brush + (]) · B4: Brush (B)",
            [Key("Z", ctrl: true), Key("LeftBracket"), Key("RightBracket"), Key("B")]),
        new("tab-editing", "General / Edit", "General",
            "B1: Undo (Ctrl + Z) · B2: Copy (Ctrl + C) · B3: Paste (Ctrl + V) · B4: Switch App (Alt + Tab)",
            [Key("Z", ctrl: true), Key("C", ctrl: true), Key("V", ctrl: true), Key("Tab", alt: true)]),
        new("tab-browser", "Browser", "General",
            "B1: Back (Alt + Left) · B2: Forward (Alt + Right) · B3: Close Tab (Ctrl + W) · B4: Next Tab (Ctrl + Tab)",
            [Key("Left", alt: true), Key("Right", alt: true), Key("W", ctrl: true), Key("Tab", ctrl: true)]),
    ];

    public static IReadOnlyList<PenButtonPreset> PenPresets { get; } =
    [
        new("pen-native", "Native Default",
            "Windows Ink Barrel Switch (or Right / Middle click in mouse press mode) on all pen buttons.",
            [PenPresetSlot.Default(), PenPresetSlot.Default(), PenPresetSlot.Default()]),
        new("pen-draw-pan", "Draw: Menu + Pan",
            "B1: Default (Barrel / Right-click) · B2: Space (Pan) · B3: E (Eraser).",
            [PenPresetSlot.Default(), PenPresetSlot.Key("Space"), PenPresetSlot.Key("E")]),
        new("pen-krita-erase-color", "Krita: Erase + Color",
            "B1: E (Eraser) · B2: Shift + I (Krita Show Color Selector) · B3: Space (Pan).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Key("I", shift: true), PenPresetSlot.Key("Space")]),
        new("pen-krita-erase-palette", "Krita: Erase + Palette",
            "B1: E (Eraser) · B2: Default (Right-click Krita Pop-up Palette & color wheel) · B3: Space (Pan).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Default(), PenPresetSlot.Key("Space")]),
        new("pen-draw-erase", "Draw: Erase + Undo",
            "B1: E (Eraser) · B2: Ctrl + Z (Undo) · B3: Space (Pan).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Key("Z", ctrl: true), PenPresetSlot.Key("Space")]),
        new("pen-draw-picker", "Draw: Picker + Undo",
            "B1: Alt (Eyedropper) · B2: Ctrl + Z (Undo) · B3: Space (Pan).",
            [new(false, new(AuxKind.Keyboard, new AuxCombo(false, false, true, AuxKeyBinding.None), AuxKeyBinding.None, AuxKeyBinding.None)), PenPresetSlot.Key("Z", ctrl: true), PenPresetSlot.Key("Space")]),
        new("pen-browser", "Browser: Back",
            "B1: Default (Right-click / Menu) · B2: Alt + Left (Browser Back) · B3: Ctrl + C (Copy).",
            [PenPresetSlot.Default(), PenPresetSlot.Key("Left", alt: true), PenPresetSlot.Key("C", ctrl: true)]),
        new("pen-desktop", "Desktop: Copy / Paste",
            "B1: Ctrl + C (Copy) · B2: Ctrl + V (Paste) · B3: Ctrl + Z (Undo).",
            [PenPresetSlot.Key("C", ctrl: true), PenPresetSlot.Key("V", ctrl: true), PenPresetSlot.Key("Z", ctrl: true)]),
    ];

    public static bool MatchesTabletPreset(IReadOnlyList<AuxBinding?> current, TabletButtonPreset preset)
    {
        int count = Math.Min(current.Count, preset.Buttons.Count);
        if (count == 0) return false;
        for (int i = 0; i < count; i++)
        {
            if (current[i] is not { } actual || !AppScrollPresets.Matches(actual, preset.Buttons[i]))
                return false;
        }
        return true;
    }

    public static PluginSettingStore? BuildPenSlotStore(PenPresetSlot slot, int buttonIndex) =>
        slot.UseDefaultAction
            ? PenButtonBinding.MakeDefault(buttonIndex)
            : AuxKeyBinding.MakeBinding(slot.Shortcut!);

    public static bool MatchesPenPreset(IReadOnlyList<PluginSettingStore?> stores, PenButtonPreset preset)
    {
        int count = Math.Min(stores.Count, preset.Slots.Count);
        if (count == 0) return false;
        for (int i = 0; i < count; i++)
        {
            var store = stores[i];
            var slot = preset.Slots[i];
            if (slot.UseDefaultAction)
            {
                if (PenSwitchBinding.DetectMode(store, PenSwitchKind.PenButton, i + 1) != PenSwitchBindingMode.Auto)
                    return false;
            }
            else
            {
                var actual = AuxKeyBinding.ReadBinding(store);
                if (actual == null || !AppScrollPresets.Matches(actual, slot.Shortcut!))
                    return false;
            }
        }
        return true;
    }
}
