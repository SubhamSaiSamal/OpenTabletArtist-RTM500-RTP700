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
/// (Krita, Photoshop, Clip Studio Paint, Blender, Figma, Video / Timeline, Browser &amp; Docs).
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
                new("krita-undo", "Undo", "Ctrl + Z", "Krita: Undo last stroke (Ctrl + Z)", Key("Z", ctrl: true)),
                new("krita-redo", "Redo", "Ctrl + Shift + Z", "Krita: Redo stroke (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
                new("krita-scroll-up", "Scroll Up", "0.5× ↑", "Krita: Fine scroll up (60)", Scroll("Up", 60)),
                new("krita-scroll-down", "Scroll Down", "0.5× ↓", "Krita: Fine scroll down (60)", Scroll("Down", 60)),
            ],
            WheelPairs:
            [
                new("krita-pair-brush", "Brush Size", "] / [", "CW: Increase (]) · CCW: Decrease ([)", Key("RightBracket"), Key("LeftBracket")),
                new("krita-pair-zoom", "Canvas Zoom", "+ / -", "CW: Zoom in (Ctrl + =) · CCW: Zoom out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("krita-pair-rotate", "Rotate Canvas", "6 / 4", "CW: Rotate right (6) · CCW: Rotate left (4)", Key("D6"), Key("D4")),
                new("krita-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "CW: Redo · CCW: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
                new("krita-pair-scroll", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical canvas & docker scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
            ]),
        new(
            Key: "photoshop",
            Name: "Photoshop",
            SingleActions:
            [
                new("ps-zoom-in", "Zoom In", "Ctrl + =", "Photoshop: Zoom in (Ctrl + =)", Key("Equal", ctrl: true)),
                new("ps-zoom-out", "Zoom Out", "Ctrl + -", "Photoshop: Zoom out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("ps-brush-up", "Brush Larger", "]", "Photoshop: Increase brush size (])", Key("RightBracket")),
                new("ps-brush-down", "Brush Smaller", "[", "Photoshop: Decrease brush size ([)", Key("LeftBracket")),
                new("ps-harder", "Brush Harder", "Shift + ]", "Photoshop: Increase brush hardness (Shift + ])", Key("RightBracket", shift: true)),
                new("ps-softer", "Brush Softer", "Shift + [", "Photoshop: Decrease brush hardness (Shift + [)", Key("LeftBracket", shift: true)),
                new("ps-undo", "Undo", "Ctrl + Z", "Photoshop: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("ps-redo", "Redo", "Ctrl + Shift + Z", "Photoshop: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
                new("ps-scroll-up", "Scroll Up", "0.5× ↑", "Photoshop: Smooth scroll up (60)", Scroll("Up", 60)),
                new("ps-scroll-down", "Scroll Down", "0.5× ↓", "Photoshop: Smooth scroll down (60)", Scroll("Down", 60)),
            ],
            WheelPairs:
            [
                new("ps-pair-zoom", "Canvas Zoom", "+ / -", "CW: Zoom in (Ctrl + =) · CCW: Zoom out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("ps-pair-brush", "Brush Size", "] / [", "CW: Increase (]) · CCW: Decrease ([)", Key("RightBracket"), Key("LeftBracket")),
                new("ps-pair-hardness", "Hardness", "Shift ] / [", "CW: Harder (Shift + ]) · CCW: Softer (Shift + [)", Key("RightBracket", shift: true), Key("LeftBracket", shift: true)),
                new("ps-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "CW: Redo · CCW: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
                new("ps-pair-scroll", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical panel & canvas scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
            ]),
        new(
            Key: "csp",
            Name: "Clip Studio",
            SingleActions:
            [
                new("csp-zoom-in", "Zoom In", "Ctrl + =", "Clip Studio Paint: Zoom in (Ctrl + =)", Key("Equal", ctrl: true)),
                new("csp-zoom-out", "Zoom Out", "Ctrl + -", "Clip Studio Paint: Zoom out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("csp-brush-up", "Brush Larger", "]", "Clip Studio Paint: Increase brush size (])", Key("RightBracket")),
                new("csp-brush-down", "Brush Smaller", "[", "Clip Studio Paint: Decrease brush size ([)", Key("LeftBracket")),
                new("csp-undo", "Undo", "Ctrl + Z", "Clip Studio Paint: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("csp-redo", "Redo", "Ctrl + Y", "Clip Studio Paint: Redo (Ctrl + Y)", Key("Y", ctrl: true)),
                new("csp-scroll-up", "Scroll Up", "0.5× ↑", "Clip Studio Paint: Smooth scroll up (60)", Scroll("Up", 60)),
                new("csp-scroll-down", "Scroll Down", "0.5× ↓", "Clip Studio Paint: Smooth scroll down (60)", Scroll("Down", 60)),
                new("csp-scroll-left", "Pan Left", "0.5× ←", "Clip Studio Paint: Smooth horizontal scroll left (60)", Scroll("Left", 60)),
                new("csp-scroll-right", "Pan Right", "0.5× →", "Clip Studio Paint: Smooth horizontal scroll right (60)", Scroll("Right", 60)),
            ],
            WheelPairs:
            [
                new("csp-pair-zoom", "Canvas Zoom", "+ / -", "CW: Zoom in (Ctrl + =) · CCW: Zoom out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("csp-pair-brush", "Brush Size", "] / [", "CW: Increase (]) · CCW: Decrease ([)", Key("RightBracket"), Key("LeftBracket")),
                new("csp-pair-history", "Redo / Undo", "Ctrl Y / Z", "CW: Redo (Ctrl + Y) · CCW: Undo (Ctrl + Z)", Key("Y", ctrl: true), Key("Z", ctrl: true)),
                new("csp-pair-scroll-v", "Canvas Scroll", "0.5× ↓ / ↑", "Fine vertical scroll (60)", Scroll("Down", 60), Scroll("Up", 60)),
                new("csp-pair-scroll-h", "Canvas Pan ↔", "0.5× → / ←", "Fine horizontal scroll (60)", Scroll("Right", 60), Scroll("Left", 60)),
            ]),
        new(
            Key: "blender",
            Name: "Blender",
            SingleActions:
            [
                new("bl-zoom-in", "Viewport Zoom +", "Numpad +", "Blender: Zoom viewport in (Numpad +)", Key("Add")),
                new("bl-zoom-out", "Viewport Zoom -", "Numpad -", "Blender: Zoom viewport out (Numpad -)", Key("Subtract")),
                new("bl-brush-up", "Sculpt Size +", "]", "Blender Sculpt: Increase brush radius (])", Key("RightBracket")),
                new("bl-brush-down", "Sculpt Size -", "[", "Blender Sculpt: Decrease brush radius ([)", Key("LeftBracket")),
                new("bl-frame-next", "Next Frame", "→", "Blender: Step forward 1 frame (Right)", Key("Right")),
                new("bl-frame-prev", "Prev Frame", "←", "Blender: Step back 1 frame (Left)", Key("Left")),
                new("bl-undo", "Undo", "Ctrl + Z", "Blender: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("bl-redo", "Redo", "Ctrl + Shift + Z", "Blender: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
            ],
            WheelPairs:
            [
                new("bl-pair-zoom", "Viewport Zoom", "Num + / -", "Slide down: Zoom in (+) · Slide up: Zoom out (-)", Key("Add"), Key("Subtract")),
                new("bl-pair-frame", "Timeline Frames", "→ / ←", "Slide down: Next frame (Right) · Slide up: Prev frame (Left)", Key("Right"), Key("Left")),
                new("bl-pair-sculpt", "Sculpt Size", "] / [", "Slide down: Increase (]) · Slide up: Decrease ([) brush", Key("RightBracket"), Key("LeftBracket")),
                new("bl-pair-scroll", "Outliner Scroll", "1.5× ↓ / ↑", "Smooth outliner & properties scroll (180)", Scroll("Down", 180), Scroll("Up", 180)),
            ]),
        new(
            Key: "figma",
            Name: "Figma",
            SingleActions:
            [
                new("fig-zoom-in", "Zoom In", "Ctrl + =", "Figma: Zoom in (Ctrl + =)", Key("Equal", ctrl: true)),
                new("fig-zoom-out", "Zoom Out", "Ctrl + -", "Figma: Zoom out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("fig-scroll-up", "Pan Up", "1× ↑", "Figma: Vertical pan up (120)", Scroll("Up", 120)),
                new("fig-scroll-down", "Pan Down", "1× ↓", "Figma: Vertical pan down (120)", Scroll("Down", 120)),
                new("fig-scroll-left", "Pan Left", "1× ←", "Figma: Horizontal pan left (120)", Scroll("Left", 120)),
                new("fig-scroll-right", "Pan Right", "1× →", "Figma: Horizontal pan right (120)", Scroll("Right", 120)),
                new("fig-undo", "Undo", "Ctrl + Z", "Figma: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("fig-redo", "Redo", "Ctrl + Shift + Z", "Figma: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
            ],
            WheelPairs:
            [
                new("fig-pair-zoom", "Canvas Zoom", "+ / -", "CW: Zoom in (Ctrl + =) · CCW: Zoom out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("fig-pair-scroll-v", "Vertical Pan", "1× ↓ / ↑", "Vertical canvas pan (120)", Scroll("Down", 120), Scroll("Up", 120)),
                new("fig-pair-scroll-h", "Horizontal Pan ↔", "1× → / ←", "Horizontal canvas pan (120)", Scroll("Right", 120), Scroll("Left", 120)),
                new("fig-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "CW: Redo · CCW: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
            ]),
        new(
            Key: "video",
            Name: "Premiere / Resolve",
            SingleActions:
            [
                new("vid-frame-next", "Next Frame", "→", "Timeline: Step forward 1 frame (Right)", Key("Right")),
                new("vid-frame-prev", "Prev Frame", "←", "Timeline: Step back 1 frame (Left)", Key("Left")),
                new("vid-zoom-in", "Zoom Timeline +", "Ctrl + =", "Timeline: Zoom in (Ctrl + =)", Key("Equal", ctrl: true)),
                new("vid-zoom-out", "Zoom Timeline -", "Ctrl + -", "Timeline: Zoom out (Ctrl + -)", Key("Minus", ctrl: true)),
                new("vid-scroll-left", "Timeline Left", "1× ←", "Timeline: Horizontal scroll left (120)", Scroll("Left", 120)),
                new("vid-scroll-right", "Timeline Right", "1× →", "Timeline: Horizontal scroll right (120)", Scroll("Right", 120)),
                new("vid-undo", "Undo", "Ctrl + Z", "Timeline: Undo (Ctrl + Z)", Key("Z", ctrl: true)),
                new("vid-redo", "Redo", "Ctrl + Shift + Z", "Timeline: Redo (Ctrl + Shift + Z)", Key("Z", ctrl: true, shift: true)),
            ],
            WheelPairs:
            [
                new("vid-pair-frame", "Frame Scrub", "→ / ←", "CW: Next frame (Right) · CCW: Prev frame (Left)", Key("Right"), Key("Left")),
                new("vid-pair-scroll-h", "Timeline Scroll ↔", "1× → / ←", "Horizontal timeline scroll (120)", Scroll("Right", 120), Scroll("Left", 120)),
                new("vid-pair-zoom", "Timeline Zoom", "+ / -", "CW: Zoom in (Ctrl + =) · CCW: Zoom out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("vid-pair-history", "Redo / Undo", "Ctrl+Shift+Z / Z", "CW: Redo · CCW: Undo", Key("Z", ctrl: true, shift: true), Key("Z", ctrl: true)),
            ]),
        new(
            Key: "browser",
            Name: "Browser / Docs",
            SingleActions:
            [
                new("web-scroll-up-1", "Scroll Up (1×)", "1× ↑", "Standard OS scroll up (120)", Scroll("Up", 120)),
                new("web-scroll-down-1", "Scroll Down (1×)", "1× ↓", "Standard OS scroll down (120)", Scroll("Down", 120)),
                new("web-scroll-up-2", "Fast Up (2×)", "2× ↑", "Brisk page scroll up for long web pages & PDFs (240)", Scroll("Up", 240)),
                new("web-scroll-down-2", "Fast Down (2×)", "2× ↓", "Brisk page scroll down for long web pages & PDFs (240)", Scroll("Down", 240)),
                new("web-scroll-up-3", "Rapid Up (3×)", "3× ↑", "Rapid scroll up through long documents (360)", Scroll("Up", 360)),
                new("web-scroll-down-3", "Rapid Down (3×)", "3× ↓", "Rapid scroll down through long documents (360)", Scroll("Down", 360)),
                new("web-zoom-in", "Page Zoom In", "Ctrl + =", "Browser / PDF: Zoom in (Ctrl + =)", Key("Equal", ctrl: true)),
                new("web-zoom-out", "Page Zoom Out", "Ctrl + -", "Browser / PDF: Zoom out (Ctrl + -)", Key("Minus", ctrl: true)),
            ],
            WheelPairs:
            [
                new("web-pair-std", "Standard Scroll", "1× ↓ / ↑", "Balanced 1× page & document scroll (120)", Scroll("Down", 120), Scroll("Up", 120)),
                new("web-pair-fast", "Fast Web / PDF", "2× ↓ / ↑", "Brisk 2× page scroll for browsers & PDFs (240)", Scroll("Down", 240), Scroll("Up", 240)),
                new("web-pair-rapid", "Rapid Docs", "3× ↓ / ↑", "Rapid 3× scroll for long feeds & sheets (360)", Scroll("Down", 360), Scroll("Up", 360)),
                new("web-pair-zoom", "Page Zoom", "+ / -", "CW: Zoom in (Ctrl + =) · CCW: Zoom out (Ctrl + -)", Key("Equal", ctrl: true), Key("Minus", ctrl: true)),
                new("web-pair-horiz", "Horizontal ↔", "1× → / ←", "Horizontal spreadsheet / wide page scroll (120)", Scroll("Right", 120), Scroll("Left", 120)),
            ]),
    ];
}
