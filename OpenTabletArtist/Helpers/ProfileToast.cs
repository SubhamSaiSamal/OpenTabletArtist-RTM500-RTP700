using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OpenTabletArtist.Helpers;

/// <summary>
/// A small transient "Switched to …" overlay shown when a profile hotkey fires (#320). It's a topmost,
/// non-activating tool window so it appears over whatever app the user is drawing in and never steals
/// keyboard focus mid-stroke. Auto-dismisses after a moment with a fade. Only one is on screen at a time
/// — a rapid second switch replaces the first. UI-thread only.
/// <para>
/// It has two looks. <see cref="Show"/> is the card: a deliberate change of state the artist asked for by
/// name (a preset loaded, a display switched). <see cref="ShowPill"/> is the HUD pill: smaller, quieter and
/// shorter-lived, for the running commentary of tablet actions (an express key pressed, a group of buttons
/// switched off), which would be noise at card size.
/// </para>
/// </summary>
public static class ProfileToast
{
    private static Window? _current;
    private static DispatcherTimer? _timer;

    private static readonly TimeSpan Linger = TimeSpan.FromMilliseconds(1900);
    private static readonly TimeSpan PillLinger = TimeSpan.FromMilliseconds(1000);
    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(200);

    /// <summary>Show a toast with the given message (e.g. «Switched to "Portrait"»). <paramref name="iconKey"/>
    /// is the resource key of the leading PathIcon geometry (see Themes/Icons.axaml) — the default
    /// "IconKeyboard" marks a hotkey-driven switch; callers pass a different key for other triggers
    /// (e.g. "IconApplication" for an automatic per-app switch). Call on the UI thread.</summary>
    public static void Show(string message, string iconKey = "IconKeyboard") =>
        Present(message, iconKey, pill: false);

    /// <summary>Show the compact HUD pill: one line of small text, a muted icon, gone in a second. Same
    /// window rules as <see cref="Show"/> (topmost, never takes focus, one at a time). Call on the UI
    /// thread.</summary>
    public static void ShowPill(string message, string iconKey = "IconButtonPointer") =>
        Present(message, iconKey, pill: true);

    private static void Present(string message, string iconKey, bool pill)
    {
        Dismiss();

        // A HUD shown over arbitrary apps must not inherit translucent theme brushes (the backdrop bleeds
        // through and the text washes out). Use a fixed opaque dark card with white text so it's legible
        // over anything — light drawing canvas, browser, or the pink Sakura backdrop.
        var accent = Brush("AccentBrush", Color.FromRgb(0x8F, 0xA6, 0xFF));

        // The pill drops what makes the card a card: no accent outline, a hairline in its place, a
        // fully-rounded end, and a slightly see-through fill so it sits on the canvas instead of over it.
        var ink = new SolidColorBrush(Color.FromRgb(0xF4, 0xF5, 0xFA));
        var card = new Border
        {
            Background = new SolidColorBrush(pill
                ? Color.FromArgb(0xE0, 0x22, 0x24, 0x30)
                : Color.FromRgb(0x22, 0x24, 0x30)),
            BorderBrush = pill ? new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)) : accent,
            BorderThickness = new Thickness(pill ? 1 : 1.5),
            CornerRadius = new CornerRadius(pill ? 999 : 12),
            Padding = pill ? new Thickness(14, 7) : new Thickness(18, 13),
            Opacity = 0,
            BoxShadow = new BoxShadows(new BoxShadow
            {
                Blur = pill ? 12 : 22,
                OffsetY = pill ? 3 : 5,
                Color = Color.FromArgb(pill ? (byte)0x44 : (byte)0x66, 0, 0, 0),
            }),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = pill ? 8 : 12,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new PathIcon
                    {
                        // IconKeyboard for a hotkey switch; a different key marks another trigger (#551).
                        Data = Geometry(iconKey),
                        Width = pill ? 14 : 22,
                        Height = pill ? 14 : 22,
                        Foreground = accent,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = message,
                        FontSize = pill ? 12.5 : 14,
                        FontWeight = pill ? FontWeight.Medium : FontWeight.SemiBold,
                        Foreground = ink,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        };
        card.Transitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = Fade },
        };

        var window = new Window
        {
            Background = Brushes.Transparent,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = false,
            Topmost = true,
            ShowActivated = false, // never grab focus from the app the user is drawing in
            // Outer padding leaves room for the card's drop shadow (transparent window would clip it).
            Content = new Border { Padding = new Thickness(20), Child = card },
        };

        window.WindowDecorations = WindowDecorations.None;

        _current = window;
        window.Show();
        PositionBottomCenter(window);
        // Avalonia's Topmost isn't reliably applied to a never-activated (ShowActivated=false) window, so
        // it can end up below the foreground app. Assert HWND_TOPMOST natively as the last step — with
        // NOACTIVATE so it floats above other apps without stealing focus mid-stroke. Windows only;
        // elsewhere Topmost is all there is to ask for.
        ForceTopmost(window);

        // Fade in once the window is laid out, then schedule the fade-out + close.
        Dispatcher.UIThread.Post(() => { if (_current == window) card.Opacity = 1; },
            DispatcherPriority.Loaded);

        _timer = new DispatcherTimer { Interval = pill ? PillLinger : Linger };
        _timer.Tick += (_, _) =>
        {
            _timer?.Stop();
            _timer = null;
            if (_current != window) return;
            card.Opacity = 0;
            var closeTimer = new DispatcherTimer { Interval = Fade };
            closeTimer.Tick += (_, _) =>
            {
                closeTimer.Stop();
                if (_current == window) { _current = null; window.Close(); }
            };
            closeTimer.Start();
        };
        _timer.Start();
    }

    /// <summary>Close any visible toast immediately (used before showing a new one).</summary>
    public static void Dismiss()
    {
        _timer?.Stop();
        _timer = null;
        var w = _current;
        _current = null;
        w?.Close();
    }

    private static void PositionBottomCenter(Window window)
    {
        var screen = window.Screens?.ScreenFromWindow(window) ?? window.Screens?.Primary;
        if (screen is null) return;

        var wa = screen.WorkingArea;                       // physical px, excludes the taskbar
        var size = window.FrameSize ?? window.ClientSize;  // logical (DIPs)
        var w = (int)(size.Width * screen.Scaling);
        var h = (int)(size.Height * screen.Scaling);

        window.Position = new PixelPoint(
            wa.X + (wa.Width - w) / 2,
            wa.Y + wa.Height - h - (int)(48 * screen.Scaling));
    }

    private static IBrush Brush(string key, Color fallback)
        => Application.Current?.TryFindResource(key, out var res) == true && res is IBrush b
            ? b
            : new SolidColorBrush(fallback);

    // Resolve a PathIcon geometry from Themes/Icons.axaml by key (null if missing — PathIcon just renders
    // empty, which is fine for a transient toast).
    private static Geometry? Geometry(string key)
        => Application.Current?.TryFindResource(key, out var res) == true && res is Geometry g ? g : null;

    // ── Native "float above other apps" (Windows) ───────────────────────────────
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int cx, int cy, uint flags);

    private static void ForceTopmost(Window window)
    {
        if (!OperatingSystem.IsWindows()) return;
        var handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero) return;
        try
        {
            SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
        catch (DllNotFoundException) { /* non-Windows: Topmost=true is the best we can do */ }
    }
}
