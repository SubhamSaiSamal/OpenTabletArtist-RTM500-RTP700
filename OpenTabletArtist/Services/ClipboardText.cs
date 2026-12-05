using System;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenTabletArtist.Services;

/// <summary>
/// Copies plain text to the system clipboard: CF_UNICODETEXT on Windows, <c>wl-copy</c> / <c>xclip</c> /
/// <c>xsel</c> on Linux, <c>pbcopy</c> on macOS. A tiny sibling to <see cref="ClipboardImage"/>, used by
/// the calibration report's "Copy" action (#460) so a view-model can put text on the clipboard without
/// needing a visual/TopLevel.
/// </summary>
public static class ClipboardText
{
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    public static bool TrySet(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        if (OperatingSystem.IsLinux()) return TryPipe(text, LinuxCommands);
        if (OperatingSystem.IsMacOS()) return TryPipe(text, MacCommands);
        if (!OperatingSystem.IsWindows()) return false;

        var buffer = Encoding.Unicode.GetBytes(text + '\0');
        var hMem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)buffer.Length);
        if (hMem == IntPtr.Zero) return false;

        var ptr = GlobalLock(hMem);
        if (ptr == IntPtr.Zero) { GlobalFree(hMem); return false; }
        try { Marshal.Copy(buffer, 0, ptr, buffer.Length); }
        finally { GlobalUnlock(hMem); }

        if (!OpenClipboard(IntPtr.Zero)) { GlobalFree(hMem); return false; }
        try
        {
            EmptyClipboard();
            if (SetClipboardData(CF_UNICODETEXT, hMem) == IntPtr.Zero)
            {
                GlobalFree(hMem); // SetClipboardData failed → we still own the handle
                return false;
            }
            return true; // on success the clipboard owns hMem
        }
        finally { CloseClipboard(); }
    }

    // Wayland first, then the X11 tools.
    private static readonly string[][] LinuxCommands =
    [
        ["wl-copy"],
        ["xclip", "-selection", "clipboard"],
        ["xsel", "--clipboard", "--input"],
    ];

    // pbcopy ships with macOS. By absolute path, so a PATH trimmed by launchd (an app started at login
    // inherits very little) cannot hide it.
    private static readonly string[][] MacCommands =
    [
        ["/usr/bin/pbcopy"],
    ];

    /// <summary>Feeds <paramref name="text"/> to the first of <paramref name="commands"/> that accepts it.</summary>
    private static bool TryPipe(string text, string[][] commands)
    {
        foreach (var cmd in commands)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(cmd[0])
                {
                    RedirectStandardInput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    // Without this the text goes out in the process's default encoding, which under
                    // launchd is not UTF-8 and turns every non-ASCII character into a question mark.
                    StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                };
                for (int i = 1; i < cmd.Length; i++) psi.ArgumentList.Add(cmd[i]);
                using var proc = System.Diagnostics.Process.Start(psi);
                if (proc == null) continue;
                proc.StandardInput.Write(text);
                proc.StandardInput.Close();
                proc.WaitForExit(3000);
                if (proc.ExitCode == 0) return true;
            }
            catch { /* tool not installed — try next */ }
        }
        return false;
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr hMem);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr hMem);
    [DllImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool GlobalUnlock(IntPtr hMem);
    [DllImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [DllImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseClipboard();
    [DllImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
}
