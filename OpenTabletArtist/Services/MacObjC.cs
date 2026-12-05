using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace OpenTabletArtist.Services;

/// <summary>
/// The few Objective-C runtime calls the macOS integrations need (the pasteboard, the frontmost
/// application). A hand-rolled binding rather than a dependency: it is four selectors' worth of AppKit.
/// Each <c>objc_msgSend</c> overload is declared with the exact native signature it is used for, which is
/// what the ARM64 calling convention requires.
/// </summary>
[SupportedOSPlatform("macos")]
internal static class MacObjC
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const string AppKitPath = "/System/Library/Frameworks/AppKit.framework/AppKit";

    [DllImport(ObjC)] public static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)] public static extern IntPtr sel_registerName(string name);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    public static extern IntPtr Send(IntPtr receiver, IntPtr selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr bytes, nuint length);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool SendBool(IntPtr receiver, IntPtr selector, IntPtr arg1, IntPtr arg2);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    public static extern int SendInt(IntPtr receiver, IntPtr selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    public static extern void SendVoid(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.I1)] bool arg);

    /// <summary>Bring this application in front of the others. A window's own <c>Activate</c> orders it
    /// front within the app, which is not enough when a different app is the active one, as it is when a
    /// second launch asks the running copy to show itself. Best-effort.</summary>
    public static void ActivateApp()
    {
        try
        {
            var app = Send(Class("NSApplication"), Selector("sharedApplication"));
            if (app != IntPtr.Zero) SendVoid(app, Selector("activateIgnoringOtherApps:"), true);
        }
        catch { /* no AppKit in this process: nothing to bring forward */ }
    }

    private static bool _appKitLoaded;

    /// <summary>Make sure AppKit's classes exist in this process. They always do inside the running app;
    /// a test host or a tool has to ask.</summary>
    public static void EnsureAppKit()
    {
        if (_appKitLoaded) return;
        NativeLibrary.TryLoad(AppKitPath, out _);
        _appKitLoaded = true;
    }

    public static IntPtr Class(string name) => objc_getClass(name);
    public static IntPtr Selector(string name) => sel_registerName(name);

    /// <summary>An autoreleased <c>NSString</c>.</summary>
    public static IntPtr NSString(string text)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(text);
        try { return Send(Class("NSString"), Selector("stringWithUTF8String:"), utf8); }
        finally { Marshal.FreeCoTaskMem(utf8); }
    }

    /// <summary>The text of an <c>NSString</c>, or null for nil.</summary>
    public static string? ToManaged(IntPtr nsString)
    {
        if (nsString == IntPtr.Zero) return null;
        var utf8 = Send(nsString, Selector("UTF8String"));
        return utf8 == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(utf8);
    }

    /// <summary>Runs <paramref name="body"/> inside an autorelease pool, so the temporaries it makes are
    /// freed when it returns instead of whenever the calling thread's run loop next turns (which, off the
    /// main thread, is never).</summary>
    public static T WithPool<T>(Func<T> body)
    {
        var pool = Send(Send(Class("NSAutoreleasePool"), Selector("alloc")), Selector("init"));
        try { return body(); }
        finally { Send(pool, Selector("drain")); }
    }
}
