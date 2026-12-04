using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Threading;

namespace OpenTabletArtist.Services;

/// <summary>
/// The application that has keyboard focus. <see cref="Names"/> is every name it is known by on this
/// platform (the process name, and on macOS the display name and bundle identifier, on X11 the window
/// class), so a rule can be written the way the artist thinks of the app.
/// </summary>
public sealed record ForegroundApp(int ProcessId, IReadOnlyList<string> Names)
{
    /// <summary>The name to show a person.</summary>
    public string DisplayName => Names.Count > 0 ? Names[0] : "";
}

/// <summary>Reports the focused application (an interface so auto-switching is testable without a desktop).</summary>
public interface IForegroundAppSource
{
    /// <summary>The focused application, or null when it cannot be told (no window has focus, a Wayland
    /// window the X server cannot see, a platform with no implementation).</summary>
    ForegroundApp? Current();
}

/// <summary>
/// Polls the focused application and raises <see cref="Changed"/> on every poll, changed or not, so a
/// listener can require a focus to have settled before acting on it.
/// </summary>
/// <remarks>
/// A poll, not a hook. The three platforms each have a notification (a WinEvent hook, an
/// <c>NSWorkspace</c> notification, a root-window property event), each with its own threading and
/// lifetime rules; reading the answer twice a second is the same four calls on the UI thread everywhere,
/// costs nothing measurable, and half a second is well inside the time it takes to pick the pen back up
/// after switching windows. It only runs while something has asked for it.
/// </remarks>
public sealed class ForegroundAppWatcher : IDisposable
{
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    private readonly IForegroundAppSource _source;
    private DispatcherTimer? _timer;

    public event Action<ForegroundApp?>? Changed;

    public ForegroundAppWatcher(IForegroundAppSource? source = null) =>
        _source = source ?? PlatformForegroundApp.Create();

    /// <summary>Whether this platform can report the focused application at all.</summary>
    public bool IsSupported => _source is not NoForegroundApp;

    public bool IsRunning => _timer is { IsEnabled: true };

    /// <summary>Start polling. UI thread.</summary>
    public void Start()
    {
        if (!IsSupported || IsRunning) return;
        _timer ??= new DispatcherTimer(Interval, DispatcherPriority.Background, (_, _) => Poll());
        _timer.Start();
    }

    public void Stop() => _timer?.Stop();

    private void Poll()
    {
        ForegroundApp? app;
        try { app = _source.Current(); }
        catch (Exception ex)
        {
            // One bad read must not end the watch, and must not be logged twice a second either.
            Debug.WriteLine($"Foreground app read failed: {ex.Message}");
            app = null;
        }
        Changed?.Invoke(app);
    }

    public void Dispose()
    {
        Stop();
        (_source as IDisposable)?.Dispose();
    }
}

internal sealed class NoForegroundApp : IForegroundAppSource
{
    public ForegroundApp? Current() => null;
}

internal static class PlatformForegroundApp
{
    public static IForegroundAppSource Create()
    {
        try
        {
            if (OperatingSystem.IsWindows()) return new WindowsForegroundApp();
            if (OperatingSystem.IsMacOS()) return new MacForegroundApp();
            if (OperatingSystem.IsLinux()) return new X11ForegroundApp();
        }
        catch (Exception ex)
        {
            AppLog.Warn("The focused application can't be read on this system.", ex);
        }
        return new NoForegroundApp();
    }

    /// <summary>A process's name, or null when it has gone or cannot be opened.</summary>
    public static string? ProcessName(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch
        {
            return null;
        }
    }
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsForegroundApp : IForegroundAppSource
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    // Looking a process up by id is the only part with a cost, so it is done once per process.
    private int _lastPid;
    private ForegroundApp? _last;

    public ForegroundApp? Current()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return null;
        GetWindowThreadProcessId(window, out var pid);
        if (pid == 0) return null;
        if (pid == _lastPid && _last is not null) return _last;

        var name = PlatformForegroundApp.ProcessName((int)pid);
        _lastPid = (int)pid;
        _last = name is null ? null : new ForegroundApp((int)pid, [name]);
        return _last;
    }
}

[SupportedOSPlatform("macos")]
internal sealed class MacForegroundApp : IForegroundAppSource
{
    private int _lastPid;
    private ForegroundApp? _last;

    public MacForegroundApp() => MacObjC.EnsureAppKit();

    // NSWorkspace keeps frontmostApplication current from the main run loop, which is the thread this is
    // polled on.
    public ForegroundApp? Current() => MacObjC.WithPool(() =>
    {
        var workspace = MacObjC.Send(MacObjC.Class("NSWorkspace"), MacObjC.Selector("sharedWorkspace"));
        if (workspace == IntPtr.Zero) return null;
        var app = MacObjC.Send(workspace, MacObjC.Selector("frontmostApplication"));
        if (app == IntPtr.Zero) return null;

        int pid = MacObjC.SendInt(app, MacObjC.Selector("processIdentifier"));
        if (pid == _lastPid && _last is not null) return _last;

        var names = new List<string>(3);
        void Add(string? name)
        {
            if (!string.IsNullOrWhiteSpace(name) && !names.Contains(name)) names.Add(name);
        }
        Add(MacObjC.ToManaged(MacObjC.Send(app, MacObjC.Selector("localizedName"))));
        Add(PlatformForegroundApp.ProcessName(pid));
        Add(MacObjC.ToManaged(MacObjC.Send(app, MacObjC.Selector("bundleIdentifier"))));

        _lastPid = pid;
        _last = names.Count == 0 ? null : new ForegroundApp(pid, names);
        return _last;
    });
}

/// <summary>
/// The active window as the window manager publishes it (<c>_NET_ACTIVE_WINDOW</c> on the root), on a
/// connection of our own. Under Wayland this sees only XWayland windows; a native Wayland window reads
/// as "none", which the watcher reports as unknown.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class X11ForegroundApp : IForegroundAppSource, IDisposable
{
    private const string X11 = "libX11.so.6";
    private static readonly IntPtr AnyPropertyType = IntPtr.Zero;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int XErrorHandler(IntPtr display, IntPtr errorEvent);

    [DllImport(X11)] private static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport(X11)] private static extern int XCloseDisplay(IntPtr display);
    [DllImport(X11)] private static extern IntPtr XDefaultRootWindow(IntPtr display);
    [DllImport(X11)] private static extern IntPtr XInternAtom(IntPtr display, string name, int onlyIfExists);
    [DllImport(X11)]
    private static extern int XGetWindowProperty(IntPtr display, IntPtr window, IntPtr property,
        IntPtr offset, IntPtr length, int delete, IntPtr requestedType, out IntPtr actualType,
        out int actualFormat, out IntPtr itemCount, out IntPtr bytesAfter, out IntPtr data);
    [DllImport(X11)] private static extern int XFree(IntPtr data);
    [DllImport(X11)] private static extern int XSync(IntPtr display, int discard);
    [DllImport(X11)] private static extern IntPtr XSetErrorHandler(IntPtr handler);

    private readonly IntPtr _display;
    private readonly IntPtr _root;
    private readonly IntPtr _activeWindowAtom;
    private readonly IntPtr _pidAtom;
    private readonly IntPtr _classAtom;
    private readonly XErrorHandler _errorHandler; // held so the delegate isn't collected
    private readonly IntPtr _errorHandlerPtr;
    private IntPtr _previousErrorHandler;
    private IntPtr _lastWindow;
    private ForegroundApp? _last;
    private bool _disposed;

    public X11ForegroundApp()
    {
        _errorHandler = OnXError;
        _errorHandlerPtr = Marshal.GetFunctionPointerForDelegate(_errorHandler);
        _display = XOpenDisplay(IntPtr.Zero);
        if (_display == IntPtr.Zero) throw new InvalidOperationException("No X display.");
        _root = XDefaultRootWindow(_display);
        _activeWindowAtom = XInternAtom(_display, "_NET_ACTIVE_WINDOW", 0);
        _pidAtom = XInternAtom(_display, "_NET_WM_PID", 0);
        _classAtom = XInternAtom(_display, "WM_CLASS", 0);
    }

    // The active window can close between being named and being asked about, which X answers with a
    // BadWindow error, and Xlib's default answer to an error is to end the process. So every read happens
    // with this installed; anything about another connection goes on to whoever was there before.
    private int OnXError(IntPtr display, IntPtr errorEvent)
    {
        return display == _display ? 0 : X11ErrorChain.Forward(_previousErrorHandler, display, errorEvent);
    }

    public ForegroundApp? Current()
    {
        if (_disposed) return null;
        _previousErrorHandler = XSetErrorHandler(_errorHandlerPtr);
        try
        {
            var window = ReadLong(_root, _activeWindowAtom);
            if (window == IntPtr.Zero) { _lastWindow = IntPtr.Zero; return _last = null; }
            if (window == _lastWindow && _last is not null) return _last;

            var names = new List<string>(3);
            void Add(string? name)
            {
                if (!string.IsNullOrWhiteSpace(name) && !names.Contains(name)) names.Add(name);
            }

            // The window's own class first: the pid is whatever the client says it is, and a sandboxed
            // application (a Flatpak Krita) reports one from its own namespace, which names some
            // unrelated process here. A wrong extra name is harmless last; first, it would be the one shown.
            foreach (var part in ReadStrings(window, _classAtom)) Add(part);
            int pid = (int)ReadLong(window, _pidAtom);
            if (pid > 0) Add(PlatformForegroundApp.ProcessName(pid));

            XSync(_display, 0); // so an error from these reads arrives while the handler is still ours
            _lastWindow = window;
            return _last = names.Count == 0 ? null : new ForegroundApp(pid, names);
        }
        finally
        {
            XSetErrorHandler(_previousErrorHandler);
            _previousErrorHandler = IntPtr.Zero;
        }
    }

    // A 32-bit-format property arrives as an array of C longs, whatever the name says.
    private IntPtr ReadLong(IntPtr window, IntPtr property)
    {
        if (XGetWindowProperty(_display, window, property, IntPtr.Zero, new IntPtr(1), 0, AnyPropertyType,
                out _, out var format, out var count, out _, out var data) != 0 || data == IntPtr.Zero)
            return IntPtr.Zero;
        try { return format == 32 && count != IntPtr.Zero ? Marshal.ReadIntPtr(data) : IntPtr.Zero; }
        finally { XFree(data); }
    }

    // WM_CLASS is two NUL-terminated strings back to back: the instance name, then the class.
    private IEnumerable<string> ReadStrings(IntPtr window, IntPtr property)
    {
        if (XGetWindowProperty(_display, window, property, IntPtr.Zero, new IntPtr(256), 0, AnyPropertyType,
                out _, out var format, out var count, out _, out var data) != 0 || data == IntPtr.Zero)
            return [];
        try
        {
            if (format != 8) return [];
            var bytes = new byte[(int)count];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            return System.Text.Encoding.UTF8.GetString(bytes)
                .Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }
        finally { XFree(data); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true; // Current() must not touch the connection once it is closed
        if (_display != IntPtr.Zero) XCloseDisplay(_display);
    }
}
