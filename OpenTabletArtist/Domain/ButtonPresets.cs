using System;
using System.Collections.Generic;
using System.Linq;
using OpenTabletDriver.Desktop.Reflection;

namespace OpenTabletArtist.Domain;

/// <summary>A preset pack assigning shortcuts to a tablet's express keys (Button 1–4+).</summary>
public sealed record TabletButtonPreset(
    string Id,
    string AppKey,
    string Title,
    string Description,
    IReadOnlyList<AuxBinding> Buttons);

/// <summary>One slot in a pen barrel-button preset: either the native Adaptive Barrel Switch or a shortcut.</summary>
public sealed record PenPresetSlot(bool UseDefaultAction, AuxBinding? Shortcut = null)
{
    public static PenPresetSlot Default() => new(true);
    public static PenPresetSlot Key(string key, bool ctrl = false, bool shift = false, bool alt = false) =>
        new(false, new AuxBinding(AuxKind.Keyboard, new AuxCombo(ctrl, shift, alt, key),
            AuxKeyBinding.None, AuxKeyBinding.None));
    public static PenPresetSlot AltHold() =>
        new(false, new AuxBinding(AuxKind.Keyboard, new AuxCombo(false, false, true, AuxKeyBinding.None),
            AuxKeyBinding.None, AuxKeyBinding.None));
}

/// <summary>A preset pack for pen barrel buttons grouped under a target application.</summary>
public sealed record PenButtonPreset(
    string Id,
    string AppKey,
    string Title,
    string Description,
    IReadOnlyList<PenPresetSlot> Slots);

/// <summary>Application tab metadata shared across Tablet Buttons and Pen Buttons preset bars.</summary>
public sealed record ButtonPresetApp(string Key, string Name);

/// <summary>Curated per-app preset packs for tablet express keys and pen barrel buttons.</summary>
public static class ButtonPresets
{
    private static AuxBinding Key(string key, bool ctrl = false, bool shift = false, bool alt = false) =>
        new(AuxKind.Keyboard, new AuxCombo(ctrl, shift, alt, key), AuxKeyBinding.None, AuxKeyBinding.None);

    private static AuxBinding AltHold() =>
        new(AuxKind.Keyboard, new AuxCombo(false, false, true, AuxKeyBinding.None),
            AuxKeyBinding.None, AuxKeyBinding.None);

    public static IReadOnlyList<ButtonPresetApp> Apps { get; } =
    [
        new("krita", "Krita"),
        new("photoshop", "Photoshop"),
        new("csp", "Clip Studio"),
        new("blender", "Blender"),
        new("general", "General"),
    ];

    public static ButtonPresetApp FindApp(string? key) =>
        Apps.FirstOrDefault(a => string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase)) ?? Apps[0];

    public static IReadOnlyList<TabletButtonPreset> TabletPresets { get; } =
    [
        // Krita
        new("tab-krita-color", "krita", "Erase + Color",
            "B1: Eraser (E) · B2: Color Selector (Shift + I) · B3: Undo (Ctrl + Z) · B4: Pan (Space)",
            [Key("E"), Key("I", shift: true), Key("Z", ctrl: true), Key("Space")]),
        new("tab-krita", "krita", "Draw Essentials",
            "B1: Undo (Ctrl + Z) · B2: Redo (Ctrl + Shift + Z) · B3: Pan (Space) · B4: Eraser (E)",
            [Key("Z", ctrl: true), Key("Z", ctrl: true, shift: true), Key("Space"), Key("E")]),
        new("tab-krita-brush", "krita", "Brush & Color Picker",
            "B1: Brush Smaller ([) · B2: Brush Larger (]) · B3: Color Picker (P) · B4: Eraser (E)",
            [Key("LeftBracket"), Key("RightBracket"), Key("P"), Key("E")]),

        // Photoshop
        new("tab-ps-color", "photoshop", "Erase + Eyedropper",
            "B1: Eraser (E) · B2: Hold Eyedropper (Alt) · B3: Undo (Ctrl + Z) · B4: Pan (Space)",
            [Key("E"), AltHold(), Key("Z", ctrl: true), Key("Space")]),
        new("tab-ps", "photoshop", "Draw Essentials",
            "B1: Undo (Ctrl + Z) · B2: Hold Eyedropper (Alt) · B3: Pan (Space) · B4: Eraser (E)",
            [Key("Z", ctrl: true), AltHold(), Key("Space"), Key("E")]),
        new("tab-ps-tools", "photoshop", "Picker Tool & Brush",
            "B1: Eyedropper Tool (I) · B2: Eraser (E) · B3: Brush Smaller ([) · B4: Brush Larger (])",
            [Key("I"), Key("E"), Key("LeftBracket"), Key("RightBracket")]),

        // Clip Studio Paint
        new("tab-csp-color", "csp", "Erase + Eyedropper",
            "B1: Eraser (E) · B2: Hold Eyedropper (Alt) · B3: Undo (Ctrl + Z) · B4: Pan (Space)",
            [Key("E"), AltHold(), Key("Z", ctrl: true), Key("Space")]),
        new("tab-csp-trans", "csp", "Transparent + Picker",
            "B1: Transparent Color (C) · B2: Hold Eyedropper (Alt) · B3: Undo (Ctrl + Z) · B4: Redo (Ctrl + Y)",
            [Key("C"), AltHold(), Key("Z", ctrl: true), Key("Y", ctrl: true)]),
        new("tab-csp", "csp", "Draw Essentials",
            "B1: Undo (Ctrl + Z) · B2: Redo (Ctrl + Y) · B3: Pan (Space) · B4: Eraser (E)",
            [Key("Z", ctrl: true), Key("Y", ctrl: true), Key("Space"), Key("E")]),

        // Blender
        new("tab-blender-paint", "blender", "Sample Color & Brush",
            "B1: Sample Color (Shift + X) · B2: Brush Radius (F) · B3: Undo (Ctrl + Z) · B4: Redo (Ctrl + Shift + Z)",
            [Key("X", shift: true), Key("F"), Key("Z", ctrl: true), Key("Z", ctrl: true, shift: true)]),
        new("tab-blender-sculpt", "blender", "Sculpt & History",
            "B1: Brush Radius (F) · B2: Size - ([) · B3: Size + (]) · B4: Undo (Ctrl + Z)",
            [Key("F"), Key("LeftBracket"), Key("RightBracket"), Key("Z", ctrl: true)]),

        // General / Browser
        new("tab-editing", "general", "Edit & Undo",
            "B1: Undo (Ctrl + Z) · B2: Copy (Ctrl + C) · B3: Paste (Ctrl + V) · B4: Switch App (Alt + Tab)",
            [Key("Z", ctrl: true), Key("C", ctrl: true), Key("V", ctrl: true), Key("Tab", alt: true)]),
        new("tab-browser", "general", "Browser Navigation",
            "B1: Back (Alt + Left) · B2: Forward (Alt + Right) · B3: Close Tab (Ctrl + W) · B4: Next Tab (Ctrl + Tab)",
            [Key("Left", alt: true), Key("Right", alt: true), Key("W", ctrl: true), Key("Tab", ctrl: true)]),
    ];

    public static IReadOnlyList<PenButtonPreset> PenPresets { get; } =
    [
        // Krita
        new("pen-krita-erase-color", "krita", "Erase + Color Selector",
            "B1: Eraser (E) · B2: Show Color Selector (Shift + I) · B3: Pan (Space).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Key("I", shift: true), PenPresetSlot.Key("Space")]),
        new("pen-krita-erase-palette", "krita", "Erase + Pop-up Palette",
            "B1: Eraser (E) · B2: Default (Right-Click Krita Pop-up Palette & Color Wheel) · B3: Pan (Space).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Default(), PenPresetSlot.Key("Space")]),
        new("pen-krita-erase-undo", "krita", "Erase + Undo",
            "B1: Eraser (E) · B2: Undo (Ctrl + Z) · B3: Pan (Space).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Key("Z", ctrl: true), PenPresetSlot.Key("Space")]),
        new("pen-krita-picker-undo", "krita", "Color Picker + Undo",
            "B1: Color Picker (P) · B2: Undo (Ctrl + Z) · B3: Show Color Selector (Shift + I).",
            [PenPresetSlot.Key("P"), PenPresetSlot.Key("Z", ctrl: true), PenPresetSlot.Key("I", shift: true)]),

        // Photoshop
        new("pen-ps-erase-picker", "photoshop", "Erase + Eyedropper",
            "B1: Eraser (E) · B2: Hold Eyedropper (Alt) · B3: Pan (Space).",
            [PenPresetSlot.Key("E"), PenPresetSlot.AltHold(), PenPresetSlot.Key("Space")]),
        new("pen-ps-erase-tool", "photoshop", "Erase + Eyedropper Tool",
            "B1: Eraser (E) · B2: Eyedropper Tool (I) · B3: Undo (Ctrl + Z).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Key("I"), PenPresetSlot.Key("Z", ctrl: true)]),
        new("pen-ps-menu-pan", "photoshop", "Menu + Pan",
            "B1: Default (Barrel / Right-Click) · B2: Pan (Space) · B3: Eraser (E).",
            [PenPresetSlot.Default(), PenPresetSlot.Key("Space"), PenPresetSlot.Key("E")]),

        // Clip Studio Paint
        new("pen-csp-erase-picker", "csp", "Erase + Eyedropper",
            "B1: Eraser (E) · B2: Hold Eyedropper (Alt) · B3: Pan (Space).",
            [PenPresetSlot.Key("E"), PenPresetSlot.AltHold(), PenPresetSlot.Key("Space")]),
        new("pen-csp-trans-picker", "csp", "Transparent + Eyedropper",
            "B1: Transparent Eraser (C) · B2: Eyedropper Tool (I) · B3: Undo (Ctrl + Z).",
            [PenPresetSlot.Key("C"), PenPresetSlot.Key("I"), PenPresetSlot.Key("Z", ctrl: true)]),
        new("pen-csp-erase-undo", "csp", "Erase + Undo",
            "B1: Eraser (E) · B2: Undo (Ctrl + Z) · B3: Redo (Ctrl + Y).",
            [PenPresetSlot.Key("E"), PenPresetSlot.Key("Z", ctrl: true), PenPresetSlot.Key("Y", ctrl: true)]),

        // Blender
        new("pen-blender-color-undo", "blender", "Sample Color + Undo",
            "B1: Sample Color (Shift + X) · B2: Undo (Ctrl + Z) · B3: Brush Radius (F).",
            [PenPresetSlot.Key("X", shift: true), PenPresetSlot.Key("Z", ctrl: true), PenPresetSlot.Key("F")]),
        new("pen-blender-radius-color", "blender", "Brush Radius + Sample Color",
            "B1: Brush Radius (F) · B2: Sample Color (Shift + X) · B3: Undo (Ctrl + Z).",
            [PenPresetSlot.Key("F"), PenPresetSlot.Key("X", shift: true), PenPresetSlot.Key("Z", ctrl: true)]),

        // General / Browser / Windows Ink Native
        new("pen-native", "general", "Native Default",
            "Windows Ink Barrel Switch (or Right / Middle Click in Mouse Press Mode) on all pen buttons.",
            [PenPresetSlot.Default(), PenPresetSlot.Default(), PenPresetSlot.Default()]),
        new("pen-browser", "general", "Browser Back",
            "B1: Default (Right-Click / Menu) · B2: Back (Alt + Left) · B3: Copy (Ctrl + C).",
            [PenPresetSlot.Default(), PenPresetSlot.Key("Left", alt: true), PenPresetSlot.Key("C", ctrl: true)]),
        new("pen-desktop", "general", "Copy & Paste",
            "B1: Copy (Ctrl + C) · B2: Paste (Ctrl + V) · B3: Undo (Ctrl + Z).",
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
