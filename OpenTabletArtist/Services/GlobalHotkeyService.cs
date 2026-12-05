using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using Avalonia.Threading;

namespace OpenTabletArtist.Services;

/// <summary>How well global hotkeys work on this machine, for the Hotkeys page to say so honestly.</summary>
public enum HotkeyAvailability
{
    /// <summary>Chords fire whichever application is focused.</summary>
    Available,
    /// <summary>Chords register, but the session only delivers them some of the time (Wayland: while an
    /// X11 application has focus).</summary>
    Limited,
    /// <summary>Nothing can be registered here.</summary>
    Unavailable,
}

/// <summary>
/// System-wide keyboard hotkeys (#320). One class for callers, one backend per platform:
/// <list type="bullet">
/// <item><b>Windows</b>: a hidden message-only window + <c>RegisterHotKey</c>. <c>WM_HOTKEY</c> is delivered
/// to our own WndProc, pumped by the Avalonia UI thread's message loop.</item>
/// <item><b>macOS</b>: Carbon <c>RegisterEventHotKey</c> on the application event target. It needs no
/// Accessibility or Input Monitoring grant, and the events arrive on the main run loop Avalonia already
/// drives.</item>
/// <item><b>Linux</b>: X11 <c>XGrabKey</c> on the root window, on a connection of our own. Under Wayland
/// this reaches the X server XWayland provides, so a chord fires only while an X11 application has focus;
/// <see cref="Availability"/> reports that as <see cref="HotkeyAvailability.Limited"/>.</item>
/// </list>
/// Construct and drive it on the UI thread. Registrations survive the main window being minimized to the
/// tray (#72).
///
/// Callers register a chord and get back an opaque id; <see cref="HotkeyPressed"/> fires (on the UI
/// thread) with that id when the chord is pressed. Register returns 0 when the chord could not be taken
/// (on Windows and X11, typically because another application owns it), so the caller can surface a
/// conflict rather than fail silently.
/// </summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private readonly IHotkeyBackend? _backend;
    private int _nextId = 1;

    /// <summary>Fired on the UI thread with the id returned by <see cref="TryRegister"/> when its chord fires.</summary>
    public event Action<int>? HotkeyPressed;

    /// <summary>Whether chords can be registered here, and how reliably they fire.</summary>
    public HotkeyAvailability Availability { get; }

    public GlobalHotkeyService()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                _backend = new WindowsHotkeyBackend(id => HotkeyPressed?.Invoke(id));
            else if (OperatingSystem.IsMacOS())
                _backend = new MacHotkeyBackend(RaiseOnUiThread);
            else if (OperatingSystem.IsLinux())
                _backend = new X11HotkeyBackend(RaiseOnUiThread);
        }
        catch (Exception ex)
        {
            // A missing native library or a refused connection: registrations no-op, as they did when this
            // class was Windows-only. Logged, because "my hotkeys do nothing" is otherwise unexplained.
            AppLog.Warn("Global hotkeys are unavailable.", ex);
            _backend = null;
        }

        if (_backend is { IsUsable: false })
        {
            _backend.Dispose();
            _backend = null;
        }

        Availability = _backend is null
            ? HotkeyAvailability.Unavailable
            : SessionAvailability(
                OperatingSystem.IsLinux(),
                Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"),
                Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
    }

    /// <summary>
    /// What a working backend can promise in this desktop session. Pure (the environment is passed in), so
    /// the Wayland rule is testable without one.
    /// </summary>
    public static HotkeyAvailability SessionAvailability(bool isLinux, string? sessionType, string? waylandDisplay) =>
        isLinux && (string.Equals(sessionType, "wayland", StringComparison.OrdinalIgnoreCase)
                    || !string.IsNullOrEmpty(waylandDisplay))
            ? HotkeyAvailability.Limited
            : HotkeyAvailability.Available;

    // The macOS and X11 backends call back from inside a native event dispatch (X11: from its own thread).
    // Posting keeps app logic out of that frame and puts every platform's callback on the UI thread.
    private void RaiseOnUiThread(int id) =>
        Dispatcher.UIThread.Post(() => HotkeyPressed?.Invoke(id));

    /// <summary>Register a chord. Returns an id (&gt; 0) on success, or 0 if the chord is unmapped, no
    /// backend is available, or the chord could not be taken (conflict).</summary>
    public int TryRegister(HotkeyChord chord)
    {
        if (_backend is null || !chord.IsRegisterable) return 0;
        int id = _nextId++;
        try { return _backend.Register(id, chord) ? id : 0; }
        catch (Exception ex)
        {
            AppLog.Warn($"Couldn't register the hotkey {chord.Display}.", ex);
            return 0;
        }
    }

    public void Unregister(int id)
    {
        if (_backend is null || id <= 0) return;
        try { _backend.Unregister(id); }
        catch (Exception ex) { AppLog.Warn("Couldn't unregister a hotkey.", ex); }
    }

    public void Dispose()
    {
        try { _backend?.Dispose(); }
        catch (Exception ex) { AppLog.Warn("Couldn't shut the hotkey backend down cleanly.", ex); }
    }
}

/// <summary>One platform's way of taking a chord system-wide.</summary>
internal interface IHotkeyBackend : IDisposable
{
    /// <summary>False when construction got as far as an object but not a working one (no window, no
    /// X display), so the service can report hotkeys as unavailable.</summary>
    bool IsUsable { get; }
    bool Register(int id, HotkeyChord chord);
    void Unregister(int id);
}

// ── Windows ──────────────────────────────────────────────────────────────────────────────────────────

[SupportedOSPlatform("windows")]
internal sealed class WindowsHotkeyBackend : IHotkeyBackend
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000; // one WM_HOTKEY per press, not one per auto-repeat tick
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public WndProc lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr hInstance, IntPtr lpParam);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    private readonly IntPtr _hwnd;
    private readonly WndProc _wndProc; // held so the delegate isn't collected while native code holds it
    private readonly Action<int> _pressed;

    public WindowsHotkeyBackend(Action<int> pressed)
    {
        _pressed = pressed;
        _wndProc = WndProcImpl;
        try
        {
            var cls = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = _wndProc,
                hInstance = GetModuleHandle(null),
                lpszClassName = "OTA_Hotkeys_" + Guid.NewGuid().ToString("N"),
            };
            RegisterClassEx(ref cls);
            _hwnd = CreateWindowEx(0, cls.lpszClassName, "", 0, 0, 0, 0, 0, HWND_MESSAGE,
                IntPtr.Zero, cls.hInstance, IntPtr.Zero);
        }
        catch
        {
            _hwnd = IntPtr.Zero; // Windows P/Invoke failure safety net → registrations no-op
        }
    }

    public bool IsUsable => _hwnd != IntPtr.Zero;

    private IntPtr WndProcImpl(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_HOTKEY)
        {
            _pressed((int)wParam);
            return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public bool Register(int id, HotkeyChord chord) =>
        _hwnd != IntPtr.Zero
        && RegisterHotKey(_hwnd, id, chord.Win32Modifiers | MOD_NOREPEAT, chord.Win32VirtualKey);

    public void Unregister(int id)
    {
        if (_hwnd != IntPtr.Zero) UnregisterHotKey(_hwnd, id);
    }

    public void Dispose()
    {
        if (_hwnd != IntPtr.Zero) DestroyWindow(_hwnd);
    }
}

// ── macOS ────────────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Carbon hot keys. The API is old but it is still the supported way to take a chord system-wide without
/// asking the user for an Accessibility or Input Monitoring grant (an event tap needs one), and a hot key
/// swallows the keystroke, as <c>RegisterHotKey</c> does on Windows.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed class MacHotkeyBackend : IHotkeyBackend
{
    private const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

    private const uint kEventClassKeyboard = 0x6B657962; // 'keyb'
    private const uint kEventHotKeyPressed = 5;
    private const uint kEventParamDirectObject = 0x2D2D2D2D; // '----'
    private const uint typeEventHotKeyID = 0x686B6964;       // 'hkid'
    private const uint Signature = 0x4F544148;               // 'OTAH'
    private const int noErr = 0;
    private const int eventNotHandledErr = -9874;

    [StructLayout(LayoutKind.Sequential)]
    private struct EventTypeSpec
    {
        public uint EventClass;
        public uint EventKind;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EventHotKeyID
    {
        public uint Signature;
        public uint Id;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EventHandlerProc(IntPtr callRef, IntPtr eventRef, IntPtr userData);

    [DllImport(Carbon)]
    private static extern IntPtr GetApplicationEventTarget();
    [DllImport(Carbon)]
    private static extern int InstallEventHandler(IntPtr target, EventHandlerProc handler, nuint numTypes,
        [In] EventTypeSpec[] types, IntPtr userData, out IntPtr handlerRef);
    [DllImport(Carbon)]
    private static extern int RemoveEventHandler(IntPtr handlerRef);
    [DllImport(Carbon)]
    private static extern int RegisterEventHotKey(uint keyCode, uint modifiers, EventHotKeyID id,
        IntPtr target, uint options, out IntPtr hotKeyRef);
    [DllImport(Carbon)]
    private static extern int UnregisterEventHotKey(IntPtr hotKeyRef);
    [DllImport(Carbon)]
    private static extern int GetEventParameter(IntPtr eventRef, uint name, uint type, IntPtr actualType,
        nuint size, IntPtr actualSize, out EventHotKeyID data);

    private readonly EventHandlerProc _handler; // held so the delegate isn't collected while Carbon holds it
    private readonly Action<int> _pressed;
    private readonly IntPtr _target;
    private readonly IntPtr _handlerRef;
    private readonly Dictionary<int, IntPtr> _refs = new();

    public MacHotkeyBackend(Action<int> pressed)
    {
        _pressed = pressed;
        _handler = OnHotKey;
        _target = GetApplicationEventTarget();
        var types = new[] { new EventTypeSpec { EventClass = kEventClassKeyboard, EventKind = kEventHotKeyPressed } };
        if (_target == IntPtr.Zero
            || InstallEventHandler(_target, _handler, 1, types, IntPtr.Zero, out _handlerRef) != noErr)
            _handlerRef = IntPtr.Zero;
    }

    public bool IsUsable => _handlerRef != IntPtr.Zero;

    private int OnHotKey(IntPtr callRef, IntPtr eventRef, IntPtr userData)
    {
        // Nothing may throw across the native frame.
        try
        {
            if (GetEventParameter(eventRef, kEventParamDirectObject, typeEventHotKeyID, IntPtr.Zero,
                    (nuint)Marshal.SizeOf<EventHotKeyID>(), IntPtr.Zero, out var hotKey) != noErr
                || hotKey.Signature != Signature)
                return eventNotHandledErr;
            _pressed((int)hotKey.Id);
            return noErr;
        }
        catch
        {
            return eventNotHandledErr;
        }
    }

    public bool Register(int id, HotkeyChord chord)
    {
        if (_handlerRef == IntPtr.Zero || chord.MacKeyCode == HotkeyChord.NoMacKeyCode) return false;
        var hotKeyId = new EventHotKeyID { Signature = Signature, Id = (uint)id };
        if (RegisterEventHotKey(chord.MacKeyCode, chord.CarbonModifiers, hotKeyId, _target, 0, out var hotKeyRef) != noErr
            || hotKeyRef == IntPtr.Zero)
            return false;
        _refs[id] = hotKeyRef;
        return true;
    }

    public void Unregister(int id)
    {
        if (_refs.Remove(id, out var hotKeyRef)) UnregisterEventHotKey(hotKeyRef);
    }

    public void Dispose()
    {
        foreach (var hotKeyRef in _refs.Values) UnregisterEventHotKey(hotKeyRef);
        _refs.Clear();
        if (_handlerRef != IntPtr.Zero) RemoveEventHandler(_handlerRef);
    }
}

// ── Linux (X11) ──────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// X11 passive key grabs on the root window. It opens a connection of its own instead of borrowing
/// Avalonia's: a grab belongs to the connection that made it, and the events it produces must be read from
/// that connection, which Avalonia's event loop is already reading.
///
/// Every Xlib call is made under <see cref="_gate"/>, and none of them blocks (the pump only calls
/// <c>XNextEvent</c> when <c>XPending</c> says an event is waiting), so the connection is used by one
/// thread at a time without relying on <c>XInitThreads</c>.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class X11HotkeyBackend : IHotkeyBackend
{
    private const string X11 = "libX11.so.6";

    private const int KeyPress = 2;
    private const int KeyRelease = 3;
    private const int MappingNotify = 34;
    private const int GrabModeAsync = 1;
    private const uint LockMask = 0x02;     // Caps Lock
    private const uint Mod2Mask = 0x10;     // Num Lock, on every common layout
    private const uint RelevantModifiers = 0x01 | 0x04 | 0x08 | 0x40; // Shift, Control, Alt, Super

    // XEvent is a union padded to 24 longs; these are the XKeyEvent fields we read, as offsets on a
    // 64-bit build (the only one shipped).
    private const int XEventSize = 192;
    private const int TimeOffset = 56;
    private const int StateOffset = 80;
    private const int KeycodeOffset = 84;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int XErrorHandler(IntPtr display, IntPtr errorEvent);

    [DllImport(X11)] private static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport(X11)] private static extern int XCloseDisplay(IntPtr display);
    [DllImport(X11)] private static extern IntPtr XDefaultRootWindow(IntPtr display);
    [DllImport(X11)] private static extern byte XKeysymToKeycode(IntPtr display, UIntPtr keysym);
    [DllImport(X11)]
    private static extern int XGrabKey(IntPtr display, int keycode, uint modifiers, IntPtr window,
        int ownerEvents, int pointerMode, int keyboardMode);
    [DllImport(X11)] private static extern int XUngrabKey(IntPtr display, int keycode, uint modifiers, IntPtr window);
    [DllImport(X11)] private static extern int XPending(IntPtr display);
    [DllImport(X11)] private static extern int XNextEvent(IntPtr display, IntPtr xevent);
    [DllImport(X11)] private static extern int XPeekEvent(IntPtr display, IntPtr xevent);
    [DllImport(X11)] private static extern int XSync(IntPtr display, int discard);
    [DllImport(X11)] private static extern IntPtr XSetErrorHandler(IntPtr handler);
    [DllImport(X11)] private static extern int XRefreshKeyboardMapping(IntPtr mappingEvent);
    [DllImport(X11)] private static extern int XkbSetDetectableAutoRepeat(IntPtr display, int detectable, IntPtr supported);

    private sealed record Grab(int Keycode, uint Modifiers);

    private readonly object _gate = new();
    private readonly Action<int> _pressed;
    private readonly IntPtr _display;
    private readonly IntPtr _root;
    private readonly Dictionary<int, Grab> _grabs = new();
    private readonly HashSet<int> _down = new(); // ids whose key is held, so auto-repeat fires once
    private readonly XErrorHandler _errorHandler; // held so the delegate isn't collected
    private readonly IntPtr _errorHandlerPtr;
    private IntPtr _previousErrorHandler;
    private bool _grabFailed;
    private Thread? _pump;
    private volatile bool _stopping;
    private bool _disposed;

    public X11HotkeyBackend(Action<int> pressed)
    {
        _pressed = pressed;
        _errorHandler = OnXError;
        _errorHandlerPtr = Marshal.GetFunctionPointerForDelegate(_errorHandler);
        _display = XOpenDisplay(IntPtr.Zero); // null when there is no X server (or no XWayland) to reach
        _root = _display == IntPtr.Zero ? IntPtr.Zero : XDefaultRootWindow(_display);
        if (_display == IntPtr.Zero) return;

        // Ask the server to send a held key as presses only, with one release at the end. Without it a
        // held key arrives as release/press pairs, and telling those from a real release means guessing
        // from what happens to be queued (IsAutoRepeat, kept for servers that refuse this).
        try { XkbSetDetectableAutoRepeat(_display, 1, IntPtr.Zero); }
        catch (EntryPointNotFoundException) { /* an Xlib built without XKB */ }
    }

    public bool IsUsable => _display != IntPtr.Zero && !_disposed;

    // X reports a refused grab (BadAccess: another client holds it) asynchronously, through the
    // process-wide error handler. Ours is installed only for the span of one grab, and hands anything that
    // is not about our connection to whoever was installed before.
    private int OnXError(IntPtr display, IntPtr errorEvent)
    {
        if (display == _display)
        {
            _grabFailed = true;
            return 0;
        }
        return X11ErrorChain.Forward(_previousErrorHandler, display, errorEvent);
    }

    // A chord has to be grabbed once per lock-key state: to X, Ctrl+Alt+1 with Num Lock on is a different
    // modifier set from Ctrl+Alt+1 without.
    private static readonly uint[] LockVariants = [0, LockMask, Mod2Mask, LockMask | Mod2Mask];

    public bool Register(int id, HotkeyChord chord)
    {
        if (_display == IntPtr.Zero || chord.X11Keysym == 0) return false;
        lock (_gate)
        {
            if (_disposed) return false;
            int keycode = XKeysymToKeycode(_display, chord.X11Keysym);
            if (keycode == 0) return false; // the key is not on this keyboard layout

            // The server lets one client grab the same key twice without complaint, where Windows and
            // macOS refuse. Refuse here too: only one id could ever fire, and releasing either would
            // release the key for both.
            foreach (var held in _grabs.Values)
                if (held.Keycode == keycode && held.Modifiers == chord.X11Modifiers) return false;

            _grabFailed = false;
            Guarded(() =>
            {
                foreach (var extra in LockVariants)
                    XGrabKey(_display, keycode, chord.X11Modifiers | extra, _root, 0, GrabModeAsync, GrabModeAsync);
            });

            if (_grabFailed)
            {
                // Some variants may have been granted; let them all go so a refused chord holds nothing.
                Ungrab(keycode, chord.X11Modifiers);
                return false;
            }

            _grabs[id] = new Grab(keycode, chord.X11Modifiers);
            EnsurePump();
            return true;
        }
    }

    public void Unregister(int id)
    {
        if (_display == IntPtr.Zero) return;
        lock (_gate)
        {
            if (_disposed || !_grabs.Remove(id, out var grab)) return;
            _down.Remove(id);
            Ungrab(grab.Keycode, grab.Modifiers);
        }
    }

    // Caller holds _gate.
    private void Ungrab(int keycode, uint modifiers) => Guarded(() =>
    {
        foreach (var extra in LockVariants)
            XUngrabKey(_display, keycode, modifiers | extra, _root);
    });

    // Caller holds _gate. Runs Xlib requests with our error handler installed, and flushes before taking
    // it out again so anything the server objects to is reported while it is still ours. Without this an
    // error lands on whatever handler the process has, and Xlib's default one ends the process.
    private void Guarded(Action requests)
    {
        _previousErrorHandler = XSetErrorHandler(_errorHandlerPtr);
        try
        {
            requests();
            XSync(_display, 0);
        }
        finally
        {
            XSetErrorHandler(_previousErrorHandler);
            _previousErrorHandler = IntPtr.Zero;
        }
    }

    private void EnsurePump()
    {
        if (_pump != null) return;
        _pump = new Thread(Pump) { IsBackground = true, Name = "OTA-x11-hotkeys" };
        _pump.Start();
    }

    private void Pump()
    {
        var buffer = Marshal.AllocHGlobal(XEventSize);
        var peek = Marshal.AllocHGlobal(XEventSize);
        try
        {
            while (!_stopping)
            {
                var fired = new List<int>();
                lock (_gate)
                {
                    while (!_stopping && XPending(_display) > 0)
                    {
                        XNextEvent(_display, buffer);
                        int type = Marshal.ReadInt32(buffer, 0);
                        if (type == MappingNotify)
                        {
                            // The keymap changed (xmodmap, a new layout): without this Xlib goes on
                            // answering XKeysymToKeycode from the map it cached.
                            XRefreshKeyboardMapping(buffer);
                            continue;
                        }
                        if (type != KeyPress && type != KeyRelease) continue;

                        int keycode = Marshal.ReadInt32(buffer, KeycodeOffset);
                        if (type == KeyPress)
                        {
                            uint state = (uint)Marshal.ReadInt32(buffer, StateOffset) & RelevantModifiers;
                            int id = FindGrab(keycode, state);
                            if (id != 0 && _down.Add(id)) fired.Add(id);
                        }
                        else if (!IsAutoRepeat(buffer, peek, keycode))
                        {
                            // Matched on the key alone: people let go of Ctrl or Alt before the key, and
                            // the release then carries a modifier state that is no longer the chord's.
                            // Matching it like a press would leave the id "held" and swallow the next press.
                            foreach (var (id, grab) in _grabs)
                                if (grab.Keycode == keycode) _down.Remove(id);
                        }
                    }
                }

                // Raised outside the lock: the callback only posts to the UI thread, but nothing of ours
                // should run while the connection is held.
                foreach (var id in fired) _pressed(id);
                Thread.Sleep(30);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("The X11 hotkey listener stopped.", ex);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            Marshal.FreeHGlobal(peek);
        }
    }

    // Caller holds _gate. A held key arrives as release/press pairs carrying the same timestamp; a real
    // release has nothing queued behind it, or something else.
    private bool IsAutoRepeat(IntPtr released, IntPtr peek, int keycode)
    {
        if (XPending(_display) <= 0) return false;
        XPeekEvent(_display, peek);
        return Marshal.ReadInt32(peek, 0) == KeyPress
               && Marshal.ReadInt32(peek, KeycodeOffset) == keycode
               && Marshal.ReadInt64(peek, TimeOffset) == Marshal.ReadInt64(released, TimeOffset);
    }

    private int FindGrab(int keycode, uint state)
    {
        foreach (var (id, grab) in _grabs)
            if (grab.Keycode == keycode && grab.Modifiers == state) return id;
        return 0;
    }

    public void Dispose()
    {
        _stopping = true;
        _pump?.Join(500);
        if (_display == IntPtr.Zero) return;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true; // nothing may touch the connection once it is closed
            foreach (var grab in _grabs.Values) Ungrab(grab.Keycode, grab.Modifiers);
            _grabs.Clear();
            XCloseDisplay(_display);
        }
    }
}

/// <summary>
/// Passing an X error on to the handler that was installed before ours.
/// </summary>
/// <remarks>
/// Xlib has one error handler per process, and Avalonia's X11 backend installs its own. Ours go in only
/// for the length of one request batch, and an error about somebody else's connection that arrives in
/// that window belongs to the handler we displaced. It is called through the raw pointer on purpose:
/// that pointer usually comes from another assembly's managed delegate, and
/// <c>Marshal.GetDelegateForFunctionPointer</c> hands such a pointer back as the original delegate
/// object, which then fails the cast to our own delegate type, inside a native callback.
/// </remarks>
[SupportedOSPlatform("linux")]
internal static class X11ErrorChain
{
    public static unsafe int Forward(IntPtr previous, IntPtr display, IntPtr errorEvent)
    {
        if (previous == IntPtr.Zero) return 0;
        // Nothing may throw across the native frame this runs in.
        try { return ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int>)previous)(display, errorEvent); }
        catch { return 0; }
    }
}
