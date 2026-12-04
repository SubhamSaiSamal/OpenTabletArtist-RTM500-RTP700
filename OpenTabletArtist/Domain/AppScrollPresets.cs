using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenTabletArtist.Domain;

/// <summary>A single-slot binding preset belonging to a specific application (e.g. "Zoom In" or
/// "Brush Larger" under Krita / Photoshop).</summary>
public sealed record ScrollAppAction(
    string Id,
    string Title,
    string BindingText,
    string Description,
    AuxBinding Binding);

/// <summary>A paired clockwise + counter-clockwise preset for a wheel or touch strip under an app
/// (e.g. Zoom In / Zoom Out or Brush Larger / Brush Smaller).</summary>
public sealed record ScrollAppPairPreset(
    string Id,
    string Title,
    string Summary,
    string Description,
    AuxBinding Clockwise,
    AuxBinding CounterClockwise);

/// <summary>Huion-style collection of predefined wheel, touch-strip, and scroll presets grouped under a
/// target application.</summary>
public sealed record ScrollAppProfile(
    string Key,
    string Name,
    IReadOnlyList<ScrollAppAction> SingleActions,
    IReadOnlyList<ScrollAppPairPreset> WheelPairs);

/// <summary>Quick speed preset for raw MouseScrollBinding tuning (when not picking an app preset).</summary>
public sealed record ScrollSpeedChip(string Label, string Description, int Amount);

/// <summary>
/// Shared catalog of Huion-style scroll, dial, and touch-strip presets organized by application
/// (Krita, Photoshop, Clip Studio, Blender, Figma, GIMP, Aseprite, Premiere / Resolve, Browser / Docs).
/// Uses exact OpenTabletDriver key names accepted by WindowsVirtualKeyboard and cross-platform maps.
/// </summary>
public static class AppScrollPresets
{
    public static IReadOnlyList<ScrollSpeedChip> SpeedChips { get; } =
    [
        new("0.5×", "Fine scroll (60)", 60),
        new("1×", "Standard OS scroll (120)", 120),
        new("2×", "Fast scroll (240)", 240),
        new("3×", "Rapid scroll (360)", 360),
    ];

    public static IReadOnlyList<ScrollAppProfile> Apps { get; } = BuildApps();

    public static ScrollAppProfile? FindApp(string? key) =>
        Apps.FirstOrDefault(a => string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Checks whether two bindings represent the same saved action (ignoring unused fields).</summary>
    public static bool Matches(AuxBinding a, AuxBinding b)
    {
        if (a.Kind != b.Kind) return false;
        return a.Kind switch
        {
            AuxKind.Keyboard => a.Combo == b.Combo,
            AuxKind.Mouse => string.Equals(a.MouseButton, b.MouseButton, StringComparison.Ordinal),
            AuxKind.Scroll => string.Equals(a.Scroll, b.Scroll, StringComparison.Ordinal)
                              && a.ScrollAmount == b.ScrollAmount,
            _ => true,
        };
    }

    /// <summary>Finds the first app profile whose wheel pair matches the current CW/CCW bindings.</summary>
    public static string? DetectAppKey(AuxBinding clockwise, AuxBinding counterClockwise)
    {
        foreach (var app in Apps)
        {
            foreach (var pair in app.WheelPairs)
            {
                if ((Matches(clockwise, pair.Clockwise) && Matches(counterClockwise, pair.CounterClockwise))
                    || (Matches(clockwise, pair.CounterClockwise) && Matches(counterClockwise, pair.Clockwise)))
                    return app.Key;
            }
        }
        return null;
    }

    /// <summary>Finds the first app profile whose single actions contain <paramref name="binding"/>.</summary>
    public static string? DetectSingleAppKey(AuxBinding binding)
    {
        if (!binding.IsBound) return null;
        foreach (var app in Apps)
        {
            if (app.SingleActions.Any(a => Matches(binding, a.Binding)))
                return app.Key;
        }
        return null;
    }

    private static AuxBinding Key(string key, bool ctrl = false, bool shift = false, bool alt = false) =>
        new(AuxKind.Keyboard, new AuxCombo(ctrl, shift, alt, key), AuxKeyBinding.None, AuxKeyBinding.None);

    private static AuxBinding Scroll(string direction, int amount = AuxKeyBinding.DefaultScrollAmount) =>
        new(AuxKind.Scroll, AuxCombo.Unbound, AuxKeyBinding.None, direction, amount);

    private static IReadOnlyList<ScrollAppProfile> BuildApps() =>
    [
        new(
            Key: "krita",
            Name: "Krita",
            SingleActions:
            [
                new("krita-brush-up", "Brush Larger", "]", "Krita: Increase brush size (])", Key("RightBracket")),
                new("krita-brush-down", "Brush Smaller", "[", "Krita: Decrease brush size ([)", Key("LeftBracket")),
                new("krita-zoom-in", "Zoom In", "Ctrl + =", "Krita: Zoom in canvas (Ctrl + =)", Key("Equal", ctrl: true)),
                new("krita-zoom-out", "Zoom Out", "Ctrl + -", "Krita: Zoom out canvas (Ctrl + -)", Key("Minus", ctrl: true)),
                new("krita-rotate-cw", "Rotate CW", "6", "Krita: Rotate canvas clockwise (6)", Key("D6")),
                new("krita-rotate-ccw", "Rotate CCW", "4", "Krita: Rotate canvas counter-clockwise (4)", Key("D4")),
                new("krita-opacity-up", "Opacity +", "O", "Krita: Increase brush opacity (O)", Key("O")),
                new("krita-opacity-down", "Opacity -", "I", "Krita: Decrease brush opacity (I)", Key("I")),
                new("krita-layer-up", "Layer Up", "Page Up", "Krita: Select layer above (PageUp)", Key("PageUp")),
                new("krita-layer-down", "Layer Down", "Page Down", "Krita: Select layer below (PageDown)", Key("PageDown")),
                new("krita-undo", "Undo", "Ctrl + Z", "Krita: Undo last stroke (Ctrl + Z)", Key("Z", ctrl: true)),
                new("krita-redo", "Redo", "Ctrl + Shift + Z", "Krita: Redo stroke (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
                new("krita-scroll-up", "Scroll Up", "0.5× ↑", "Krita: Fine scroll up (60)", Scroll("Up", 60)),
                new("krita-scroll-down", "Scroll Down", "0.5× ↓", "Krita: Fine scroll down (60)", Scroll("Down", 60)),
            ],
            WheelPairs:
            [
                new("krita-pair-brush", "Brush Size", "] / [", "Slide Down: Increase (]) · Slide Up: Decrease ([)", Key("RightBracket"), Key("LeftBracket")),
                new("krita-pair-zoom", "Canvas Zoom", "+ / -", "Slide Down: Zoom In (Ctrl + =) · Slide Up: Zoom Out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("krita-pair-rotate", "Rotate Canvas", "6 / 4", "Slide Down: Rotate Right (6) · Slide Up: Rotate Left (4)", Key("D6"), Key("D4")),
                new("krita-pair-opacity", "Brush Opacity", "O / I", "Slide Down: Opacity Up (O) · Slide Up: Opacity Down (I)", Key("O"), Key("I")),
                new("krita-pair-layers", "Switch Layer", "PgUp / PgDn", "Slide Down: Next Layer (PageUp) · Slide Up: Prev Layer (PageDown)", Key("PageUp"), Key("PageDown")),
                new("krita-pair-frames", "Frames", "→ / ←", "Slide Down: Next Frame (Right) · Slide Up: Prev Frame (Left)", Key("Right"), Key("Left")),
                new("krita-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "Slide Down: Redo · Slide Up: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
                new("krita-pair-scroll", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical canvas & docker scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
            ]),
        new(
            Key: "photoshop",
            Name: "Photoshop",
            SingleActions:
            [
                new("ps-zoom-in", "Zoom In", "Ctrl + =", "Photoshop: Zoom In (Ctrl + =)", Key("Equal", ctrl: true)),
                new("ps-zoom-out", "Zoom Out", "Ctrl + -", "Photoshop: Zoom Out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("ps-brush-up", "Brush Larger", "]", "Photoshop: Increase Brush Size (])", Key("RightBracket")),
                new("ps-brush-down", "Brush Smaller", "[", "Photoshop: Decrease Brush Size ([)", Key("LeftBracket")),
                new("ps-harder", "Brush Harder", "Shift + ]", "Photoshop: Increase Brush Hardness (Shift + ])", Key("RightBracket", shift: true)),
                new("ps-softer", "Brush Softer", "Shift + [", "Photoshop: Decrease Brush Hardness (Shift + [)", Key("LeftBracket", shift: true)),
                new("ps-layer-up", "Next Layer Up", "Alt + ]", "Photoshop: Select Layer Above (Alt + ])", Key("RightBracket", alt: true)),
                new("ps-layer-down", "Next Layer Down", "Alt + [", "Photoshop: Select Layer Below (Alt + [)", Key("LeftBracket", alt: true)),
                new("ps-undo", "Undo", "Ctrl + Z", "Photoshop: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("ps-redo", "Redo", "Ctrl + Shift + Z", "Photoshop: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
                new("ps-scroll-up", "Scroll Up", "0.5× ↑", "Photoshop: Smooth Scroll Up (60)", Scroll("Up", 60)),
                new("ps-scroll-down", "Scroll Down", "0.5× ↓", "Photoshop: Smooth Scroll Down (60)", Scroll("Down", 60)),
            ],
            WheelPairs:
            [
                new("ps-pair-zoom", "Canvas Zoom", "+ / -", "Slide Down: Zoom In (Ctrl + =) · Slide Up: Zoom Out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("ps-pair-brush", "Brush Size", "] / [", "Slide Down: Increase (]) · Slide Up: Decrease ([)", Key("RightBracket"), Key("LeftBracket")),
                new("ps-pair-hardness", "Hardness", "Shift ] / [", "Slide Down: Harder (Shift + ]) · Slide Up: Softer (Shift + [)", Key("RightBracket", shift: true), Key("LeftBracket", shift: true)),
                new("ps-pair-layers", "Switch Layer", "Alt ] / [", "Slide Down: Layer Above (Alt + ]) · Slide Up: Layer Below (Alt + [)", Key("RightBracket", alt: true), Key("LeftBracket", alt: true)),
                new("ps-pair-order", "Move Layer", "Ctrl ] / [", "Slide Down: Bring Layer Forward (Ctrl + ]) · Slide Up: Send Backward (Ctrl + [)", Key("RightBracket", ctrl: true), Key("LeftBracket", ctrl: true)),
                new("ps-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "Slide Down: Redo · Slide Up: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
                new("ps-pair-scroll", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical panel & canvas scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
            ]),
        new(
            Key: "csp",
            Name: "Clip Studio",
            SingleActions:
            [
                new("csp-zoom-in", "Zoom In", "Ctrl + =", "Clip Studio Paint: Zoom In (Ctrl + =)", Key("Equal", ctrl: true)),
                new("csp-zoom-out", "Zoom Out", "Ctrl + -", "Clip Studio Paint: Zoom Out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("csp-brush-up", "Brush Larger", "]", "Clip Studio Paint: Increase Brush Size (])", Key("RightBracket")),
                new("csp-brush-down", "Brush Smaller", "[", "Clip Studio Paint: Decrease Brush Size ([)", Key("LeftBracket")),
                new("csp-layer-up", "Layer Above", "Alt + ]", "Clip Studio Paint: Switch to Layer Above (Alt + ])", Key("RightBracket", alt: true)),
                new("csp-layer-down", "Layer Below", "Alt + [", "Clip Studio Paint: Switch to Layer Below (Alt + [)", Key("LeftBracket", alt: true)),
                new("csp-undo", "Undo", "Ctrl + Z", "Clip Studio Paint: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("csp-redo", "Redo", "Ctrl + Y", "Clip Studio Paint: Redo (Ctrl + Y)", Key("Y", ctrl: true)),
                new("csp-scroll-up", "Scroll Up", "0.5× ↑", "Clip Studio Paint: Smooth Scroll Up (60)", Scroll("Up", 60)),
                new("csp-scroll-down", "Scroll Down", "0.5× ↓", "Clip Studio Paint: Smooth Scroll Down (60)", Scroll("Down", 60)),
                new("csp-scroll-left", "Pan Left", "0.5× ←", "Clip Studio Paint: Smooth Horizontal Scroll Left (60)", Scroll("Left", 60)),
                new("csp-scroll-right", "Pan Right", "0.5× →", "Clip Studio Paint: Smooth Horizontal Scroll Right (60)", Scroll("Right", 60)),
            ],
            WheelPairs:
            [
                new("csp-pair-zoom", "Canvas Zoom", "+ / -", "Slide Down: Zoom In (Ctrl + =) · Slide Up: Zoom Out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("csp-pair-brush", "Brush Size", "] / [", "Slide Down: Increase (]) · Slide Up: Decrease ([)", Key("RightBracket"), Key("LeftBracket")),
                new("csp-pair-layers", "Switch Layer", "Alt ] / [", "Slide Down: Layer Above (Alt + ]) · Slide Up: Layer Below (Alt + [)", Key("RightBracket", alt: true), Key("LeftBracket", alt: true)),
                new("csp-pair-history", "Redo / Undo", "Ctrl Y / Z", "Slide Down: Redo (Ctrl + Y) · Slide Up: Undo (Ctrl + Z)", Key("Y", ctrl: true), Key("Z", ctrl: true)),
                new("csp-pair-scroll-v", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
                new("csp-pair-scroll-h", "Canvas Pan ↔", "0.5× → / ←", "Fine horizontal scroll (60)", Scroll("Right", 60), Scroll("Left", 60)),
            ]),
        new(
            Key: "blender",
            Name: "Blender",
            SingleActions:
            [
                new("bl-zoom-in", "Viewport Zoom +", "Numpad +", "Blender: Zoom Viewport In (Numpad +)", Key("Add")),
                new("bl-zoom-out", "Viewport Zoom -", "Numpad -", "Blender: Zoom Viewport Out (Numpad -)", Key("Subtract")),
                new("bl-brush-up", "Sculpt Size +", "]", "Blender Sculpt: Increase Brush Radius (])", Key("RightBracket")),
                new("bl-brush-down", "Sculpt Size -", "[", "Blender Sculpt: Decrease Brush Radius ([)", Key("LeftBracket")),
                new("bl-frame-next", "Next Frame", "→", "Blender: Step Forward 1 Frame (Right)", Key("Right")),
                new("bl-frame-prev", "Prev Frame", "←", "Blender: Step Back 1 Frame (Left)", Key("Left")),
                new("bl-undo", "Undo", "Ctrl + Z", "Blender: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("bl-redo", "Redo", "Ctrl + Shift + Z", "Blender: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
                new("bl-scroll-up", "Outliner Up", "1× ↑", "Blender: Scroll Outliner / Properties Up (120)", Scroll("Up", 120)),
                new("bl-scroll-down", "Outliner Down", "1× ↓", "Blender: Scroll Outliner / Properties Down (120)", Scroll("Down", 120)),
            ],
            WheelPairs:
            [
                new("bl-pair-zoom", "Viewport Zoom", "Num + / -", "Slide Down: Zoom In (+) · Slide Up: Zoom Out (-)", Key("Add"), Key("Subtract")),
                new("bl-pair-frame", "Timeline Frames", "→ / ←", "Slide Down: Next Frame (Right) · Slide Up: Prev Frame (Left)", Key("Right"), Key("Left")),
                new("bl-pair-sculpt", "Sculpt Size", "] / [", "Slide Down: Increase (]) · Slide Up: Decrease ([) Brush", Key("RightBracket"), Key("LeftBracket")),
                new("bl-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "Slide Down: Redo · Slide Up: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
                new("bl-pair-scroll", "Outliner Scroll", "1.5× ↓ / ↑", "Smooth outliner & properties scroll (180)", Scroll("Down", 180), Scroll("Up", 180)),
            ]),
        new(
            Key: "gimp",
            Name: "GIMP",
            SingleActions:
            [
                new("gimp-brush-up", "Brush Larger", "]", "GIMP: Increase Brush Size (])", Key("RightBracket")),
                new("gimp-brush-down", "Brush Smaller", "[", "GIMP: Decrease Brush Size ([)", Key("LeftBracket")),
                new("gimp-zoom-in", "Zoom In", "=", "GIMP: Zoom In (+ / =)", Key("Equal")),
                new("gimp-zoom-out", "Zoom Out", "-", "GIMP: Zoom Out (-)", Key("Minus")),
                new("gimp-layer-up", "Layer Above", "Page Up", "GIMP: Select Previous Layer (PageUp)", Key("PageUp")),
                new("gimp-layer-down", "Layer Below", "Page Down", "GIMP: Select Next Layer (PageDown)", Key("PageDown")),
                new("gimp-undo", "Undo", "Ctrl + Z", "GIMP: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("gimp-redo", "Redo", "Ctrl + Y", "GIMP: Redo (Ctrl + Y)", Key("Y", ctrl: true)),
                new("gimp-scroll-up", "Scroll Up", "0.5× ↑", "GIMP: Fine Vertical Scroll Up (60)", Scroll("Up", 60)),
                new("gimp-scroll-down", "Scroll Down", "0.5× ↓", "GIMP: Fine Vertical Scroll Down (60)", Scroll("Down", 60)),
            ],
            WheelPairs:
            [
                new("gimp-pair-brush", "Brush Size", "] / [", "Slide Down: Larger (]) · Slide Up: Smaller ([)", Key("RightBracket"), Key("LeftBracket")),
                new("gimp-pair-zoom", "Canvas Zoom", "+ / -", "Slide Down: Zoom In (=) · Slide Up: Zoom Out (-)", Key("Equal"), Key("Minus")),
                new("gimp-pair-layers", "Switch Layer", "PgUp / PgDn", "Slide Down: Layer Above · Slide Up: Layer Below", Key("PageUp"), Key("PageDown")),
                new("gimp-pair-history", "Redo / Undo", "Ctrl Y / Z", "Slide Down: Redo (Ctrl + Y) · Slide Up: Undo (Ctrl + Z)", Key("Y", ctrl: true), Key("Z", ctrl: true)),
                new("gimp-pair-scroll", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical canvas scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
            ]),
        new(
            Key: "aseprite",
            Name: "Aseprite",
            SingleActions:
            [
                new("ase-zoom-in", "Zoom In", "Ctrl + =", "Aseprite: Zoom In (Ctrl + =)", Key("Equal", ctrl: true)),
                new("ase-zoom-out", "Zoom Out", "Ctrl + -", "Aseprite: Zoom Out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("ase-brush-up", "Brush Larger", "Numpad +", "Aseprite: Increase Brush Size (Numpad +)", Key("Add")),
                new("ase-brush-down", "Brush Smaller", "Numpad -", "Aseprite: Decrease Brush Size (Numpad -)", Key("Subtract")),
                new("ase-frame-next", "Next Frame", ".", "Aseprite: Next Frame (Period)", Key("Period")),
                new("ase-frame-prev", "Prev Frame", ",", "Aseprite: Previous Frame (Comma)", Key("Comma")),
                new("ase-undo", "Undo", "Ctrl + Z", "Aseprite: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("ase-redo", "Redo", "Ctrl + Y", "Aseprite: Redo (Ctrl + Y)", Key("Y", ctrl: true)),
                new("ase-scroll-up", "Scroll Up", "0.5× ↑", "Aseprite: Fine Scroll Up (60)", Scroll("Up", 60)),
                new("ase-scroll-down", "Scroll Down", "0.5× ↓", "Aseprite: Fine Scroll Down (60)", Scroll("Down", 60)),
            ],
            WheelPairs:
            [
                new("ase-pair-frames", "Timeline Frames", ". / ,", "Slide Down: Next Frame (.) · Slide Up: Prev Frame (,)", Key("Period"), Key("Comma")),
                new("ase-pair-zoom", "Canvas Zoom", "+ / -", "Slide Down: Zoom In (Ctrl + =) · Slide Up: Zoom Out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("ase-pair-brush", "Brush Size", "Num + / -", "Slide Down: Larger (Numpad +) · Slide Up: Smaller (Numpad -)", Key("Add"), Key("Subtract")),
                new("ase-pair-history", "Redo / Undo", "Ctrl Y / Z", "Slide Down: Redo (Ctrl + Y) · Slide Up: Undo (Ctrl + Z)", Key("Y", ctrl: true), Key("Z", ctrl: true)),
                new("ase-pair-scroll", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
            ]),
        new(
            Key: "figma",
            Name: "Figma",
            SingleActions:
            [
                new("fig-zoom-in", "Zoom In", "Ctrl + =", "Figma: Zoom In (Ctrl + =)", Key("Equal", ctrl: true)),
                new("fig-zoom-out", "Zoom Out", "Ctrl + -", "Figma: Zoom Out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("fig-order-up", "Layer Forward", "Ctrl + ]", "Figma: Bring Layer Forward (Ctrl + ])", Key("RightBracket", ctrl: true)),
                new("fig-order-down", "Layer Backward", "Ctrl + [", "Figma: Send Layer Backward (Ctrl + [)", Key("LeftBracket", ctrl: true)),
                new("fig-scroll-up", "Pan Up", "1× ↑", "Figma: Vertical Pan Up (120)", Scroll("Up", 120)),
                new("fig-scroll-down", "Pan Down", "1× ↓", "Figma: Vertical Pan Down (120)", Scroll("Down", 120)),
                new("fig-scroll-left", "Pan Left", "1× ←", "Figma: Horizontal Pan Left (120)", Scroll("Left", 120)),
                new("fig-scroll-right", "Pan Right", "1× →", "Figma: Horizontal Pan Right (120)", Scroll("Right", 120)),
                new("fig-undo", "Undo", "Ctrl + Z", "Figma: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("fig-redo", "Redo", "Ctrl + Shift + Z", "Figma: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
            ],
            WheelPairs:
            [
                new("fig-pair-zoom", "Canvas Zoom", "+ / -", "Slide Down: Zoom In (Ctrl + =) · Slide Up: Zoom Out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("fig-pair-scroll-v", "Vertical Pan", "1× ↓ / ↑", "Vertical canvas pan (120)", Scroll("Down", 120), Scroll("Up", 120)),
                new("fig-pair-scroll-h", "Horizontal Pan ↔", "1× → / ←", "Horizontal canvas pan (120)", Scroll("Right", 120), Scroll("Left", 120)),
                new("fig-pair-layers", "Layer Order", "Ctrl ] / [", "Slide Down: Bring Forward · Slide Up: Send Backward", Key("RightBracket", ctrl: true), Key("LeftBracket", ctrl: true)),
                new("fig-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "Slide Down: Redo · Slide Up: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
            ]),
        new(
            Key: "video",
            Name: "Premiere / Resolve",
            SingleActions:
            [
                new("vid-frame-next", "Next Frame", "→", "Timeline: Step Forward 1 Frame (Right)", Key("Right")),
                new("vid-frame-prev", "Prev Frame", "←", "Timeline: Step Back 1 Frame (Left)", Key("Left")),
                new("vid-zoom-in", "Zoom Timeline +", "Ctrl + =", "Timeline: Zoom In (Ctrl + =)", Key("Equal", ctrl: true)),
                new("vid-zoom-out", "Zoom Timeline -", "Ctrl + -", "Timeline: Zoom Out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("vid-clip-next", "Next Edit", "↓", "Timeline: Jump to Next Edit / Clip (Down)", Key("Down")),
                new("vid-clip-prev", "Prev Edit", "↑", "Timeline: Jump to Previous Edit / Clip (Up)", Key("Up")),
                new("vid-scroll-left", "Timeline Left", "1× ←", "Timeline: Horizontal Scroll Left (120)", Scroll("Left", 120)),
                new("vid-scroll-right", "Timeline Right", "1× →", "Timeline: Horizontal Scroll Right (120)", Scroll("Right", 120)),
                new("vid-undo", "Undo", "Ctrl + Z", "Timeline: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("vid-redo", "Redo", "Ctrl + Shift + Z", "Timeline: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
            ],
            WheelPairs:
            [
                new("vid-pair-frame", "Frame Scrub", "→ / ←", "Slide Down: Next Frame (Right) · Slide Up: Prev Frame (Left)", Key("Right"), Key("Left")),
                new("vid-pair-scroll-h", "Timeline Scroll ↔", "1× → / ←", "Horizontal timeline scroll (120)", Scroll("Right", 120), Scroll("Left", 120)),
                new("vid-pair-zoom", "Timeline Zoom", "+ / -", "Slide Down: Zoom In (Ctrl + =) · Slide Up: Zoom Out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("vid-pair-edits", "Jump Edits", "↓ / ↑", "Slide Down: Next Edit Point (Down) · Slide Up: Prev Edit (Up)", Key("Down"), Key("Up")),
                new("vid-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "Slide Down: Redo · Slide Up: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
            ]),
        new(
            Key: "browser",
            Name: "Browser / Docs",
            SingleActions:
            [
                new("web-scroll-up-1", "Scroll Up (1×)", "1× ↑", "Standard OS Scroll Up (120)", Scroll("Up", 120)),
                new("web-scroll-down-1", "Scroll Down (1×)", "1× ↓", "Standard OS Scroll Down (120)", Scroll("Down", 120)),
                new("web-scroll-up-2", "Fast Up (2×)", "2× ↑", "Brisk Page Scroll Up for Web & PDFs (240)", Scroll("Up", 240)),
                new("web-scroll-down-2", "Fast Down (2×)", "2× ↓", "Brisk Page Scroll Down for Web & PDFs (240)", Scroll("Down", 240)),
                new("web-scroll-up-3", "Rapid Up (3×)", "3× ↑", "Rapid Scroll Up for Long Documents (360)", Scroll("Up", 360)),
                new("web-scroll-down-3", "Rapid Down (3×)", "3× ↓", "Rapid Scroll Down for Long Documents (360)", Scroll("Down", 360)),
                new("web-tab-next", "Next Tab", "Ctrl + PgDn", "Browser: Switch to Next Tab (Ctrl + PageDown)", Key("PageDown", ctrl: true)),
                new("web-tab-prev", "Prev Tab", "Ctrl + PgUp", "Browser: Switch to Previous Tab (Ctrl + PageUp)", Key("PageUp", ctrl: true)),
                new("web-zoom-in", "Page Zoom In", "Ctrl + =", "Browser / PDF: Zoom In (Ctrl + =)", Key("Equal", ctrl: true)),
                new("web-zoom-out", "Page Zoom Out", "Ctrl + -", "Browser / PDF: Zoom Out (Ctrl + -)", Key("Minus", ctrl: true)),
            ],
            WheelPairs:
            [
                new("web-pair-std", "Standard Scroll", "1× ↓ / ↑", "Balanced 1× page & document scroll (120)", Scroll("Down", 120), Scroll("Up", 120)),
                new("web-pair-smooth", "Fine Scroll", "0.5× ↓ / ↑", "Smooth 0.5× slow reading scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
                new("web-pair-fast", "Fast Web / PDF", "2× ↓ / ↑", "Brisk 2× page scroll for browsers & PDFs (240)", Scroll("Down", 240), Scroll("Up", 240)),
                new("web-pair-rapid", "Rapid Docs", "3× ↓ / ↑", "Rapid 3× scroll for long feeds & sheets (360)", Scroll("Down", 360), Scroll("Up", 360)),
                new("web-pair-zoom", "Page Zoom", "+ / -", "Slide Down: Zoom In (Ctrl + =) · Slide Up: Zoom Out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("web-pair-tabs", "Switch Tabs", "Ctrl PgDn/Up", "Slide Down: Next Tab · Slide Up: Previous Tab", Key("PageDown", ctrl: true), Key("PageUp", ctrl: true)),
                new("web-pair-horiz", "Horizontal ↔", "1× → / ←", "Horizontal spreadsheet / wide page scroll (120)", Scroll("Right", 120), Scroll("Left", 120)),
            ]),
    ];
}
