using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace OpenTabletArtist.Services;

/// <summary>
/// Ensures only one instance of the app runs at a time (#191). The first ("primary") instance holds the
/// claim and listens for activation; a second instance detects the primary, signals it to surface its
/// window, and exits immediately — avoiding the duplicate window + duplicate tray icon you'd otherwise get.
///
/// The signalling is platform-specific:
/// <list type="bullet">
/// <item><b>Windows</b> — a named <see cref="Mutex"/> for the claim + a named <see cref="EventWaitHandle"/>
/// the second instance sets.</item>
/// <item><b>Linux and macOS</b> — an exclusive lock file for the claim + a Unix-domain socket the second
/// instance connects to; the connection is the whole signal. Fully raises the window on X11 and macOS; on
/// Wayland the compositor may only flag the window for attention rather than foreground it, since it
/// forbids an app from raising itself (#192). On macOS this covers the launches LaunchServices does not
/// already fold into the running app: <c>open -n</c>, the binary run directly, and a login item racing a
/// click on the Dock.</item>
/// <item><b>Anything else</b> — a no-op: every launch is treated as primary.</item>
/// </list>
///
/// The name suffix is injectable so tests can use an isolated claim/channel per run.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly string _mutexName;
    private readonly string _eventName;

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _registration;
    private FileStream? _lockFile;

    // Unix activation channel: the primary binds/listens on this socket, a second instance connects to it.
    private string? _socketPath;
    private Socket? _listenSocket;
    private CancellationTokenSource? _acceptCancel;

    private readonly string _key;

    public SingleInstance(string? key = null)
    {
        _key = key ?? "";
        var suffix = string.IsNullOrEmpty(key) ? "" : "." + key;
        _mutexName = "OpenTabletArtist.SingleInstance.Mutex" + suffix;
        _eventName = "OpenTabletArtist.SingleInstance.Show" + suffix;
    }

    /// <summary>Whether this platform uses the lock-file + Unix-socket channel.</summary>
    private static bool UsesUnixChannel => OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    /// <summary>
    /// The lock file and socket for a Unix platform. Pure (everything it depends on is passed in), so the
    /// naming is testable from any machine.
    /// </summary>
    /// <remarks>
    /// Linux keeps the long names it has always used, so a new build still sees a running older one.
    /// macOS gets short ones, and a hash in place of the key: a Unix socket path is limited to 104 bytes
    /// there, and the per-user temporary directory (<c>/var/folders/…/T/</c>) spends half of that before
    /// the file name starts.
    /// </remarks>
    internal static (string Lock, string Socket) UnixChannelPaths(
        bool isMacOS, string directory, string mutexName, string eventName, string key)
    {
        if (!isMacOS)
            return (Path.Combine(directory, mutexName + ".lock"), Path.Combine(directory, eventName + ".sock"));

        var tag = key.Length == 0
            ? ""
            : "-" + Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)), 0, 6);
        return (Path.Combine(directory, $"opentabletartist{tag}.lock"),
                Path.Combine(directory, $"opentabletartist{tag}.sock"));
    }

    /// <summary>True once <see cref="TryAcquire"/> has decided this is the primary instance.</summary>
    public bool IsPrimary { get; private set; }

    /// <summary>
    /// Claim primary ownership. Returns true if this is the first instance (the caller should run
    /// normally); false if another instance already holds it (the caller should exit — the existing
    /// instance has been signalled to surface its window).
    /// </summary>
    public bool TryAcquire()
    {
        if (UsesUnixChannel)
            return TryAcquireUnix();

        if (!OperatingSystem.IsWindows())
        {
            IsPrimary = true;
            return true;
        }

        _mutex = new Mutex(initiallyOwned: true, _mutexName, out bool createdNew);
        IsPrimary = createdNew;

        if (!IsPrimary)
        {
            // A primary instance already exists — nudge it to show its window, then we exit.
            try
            {
                if (EventWaitHandle.TryOpenExisting(_eventName, out var existing))
                    using (existing) existing.Set();
            }
            catch { /* best-effort; worst case the user clicks the tray icon themselves */ }
        }

        return IsPrimary;
    }

    private bool TryAcquireUnix()
    {
        // macOS has no XDG_RUNTIME_DIR; its temporary directory is already private to the user.
        var dir = OperatingSystem.IsMacOS()
            ? Path.GetTempPath()
            : Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR")
              ?? Path.Combine(Path.GetTempPath(), $"opentabletartist-{Environment.UserName}");
        Directory.CreateDirectory(dir);
        string lockPath;
        // _socketPath is where the primary listens for a nudge.
        (lockPath, _socketPath) = UnixChannelPaths(OperatingSystem.IsMacOS(), dir, _mutexName, _eventName, _key);
        try
        {
            // FileShare.None ensures exclusive access — a second instance's open will throw IOException.
            _lockFile = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            IsPrimary = true;
        }
        catch (IOException)
        {
            IsPrimary = false;   // another instance holds the lock
            NudgePrimaryUnix(); // ask it to surface its window (best-effort)
        }
        return IsPrimary;
    }

    /// <summary>Second-instance side: connect to the primary's socket to signal it. The connection itself
    /// is the signal (no payload); the primary's accept loop reacts. Best-effort — if the primary is still
    /// starting up (socket not yet bound) or the file is stale, the connect just fails and we exit anyway.</summary>
    private void NudgePrimaryUnix()
    {
        if (_socketPath == null) return;
        try
        {
            using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            client.Connect(new UnixDomainSocketEndPoint(_socketPath));
        }
        catch { /* primary not listening (yet) — worst case the user surfaces the window themselves */ }
    }

    /// <summary>
    /// Primary-only: run <paramref name="onActivate"/> whenever a later instance signals (i.e. the
    /// user relaunched the app). The callback runs on a thread-pool thread, so it must marshal to the
    /// UI thread before touching the window.
    /// </summary>
    public void ListenForActivation(Action onActivate)
    {
        if (!IsPrimary) return;

        if (UsesUnixChannel)
        {
            ListenForActivationUnix(onActivate);
            return;
        }

        if (!OperatingSystem.IsWindows()) return;

        _showEvent = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, _eventName);
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _showEvent, (_, _) => onActivate(), state: null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private void ListenForActivationUnix(Action onActivate)
    {
        if (_socketPath == null) return;
        try
        {
            // We hold the lock, so any leftover socket file is from a crashed prior primary — remove it so
            // Bind doesn't fail with "address already in use".
            if (File.Exists(_socketPath)) File.Delete(_socketPath);

            _listenSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            _listenSocket.Bind(new UnixDomainSocketEndPoint(_socketPath));
            _listenSocket.Listen(backlog: 4);
        }
        catch
        {
            _listenSocket?.Dispose();
            _listenSocket = null;
            return; // dedup still works; we just can't be nudged to the front
        }

        // Each connection is one "surface the window" request. The accept is asynchronous, not a thread
        // parked in a blocking Accept: closing a socket does not wake a blocked accept on macOS, and
        // Socket.Dispose waits for the call it could not interrupt, so shutdown would never finish there.
        _acceptCancel = new CancellationTokenSource();
        _ = AcceptLoopAsync(_listenSocket, onActivate, _acceptCancel.Token);
    }

    private static async Task AcceptLoopAsync(Socket listener, Action onActivate, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            Socket client;
            try { client = await listener.AcceptAsync(stop).ConfigureAwait(false); }
            catch { break; } // cancelled or disposed on shutdown (or a fatal socket error): stop listening
            try { onActivate(); } catch { /* activation callback must never kill the loop */ }
            try { client.Dispose(); } catch { }
        }
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _registration = null;
        _showEvent?.Dispose();
        _showEvent = null;

        // Cancelling ends the pending accept, and with it the loop; then the listener can close.
        if (_listenSocket != null)
        {
            try { _acceptCancel?.Cancel(); } catch { }
            try { _listenSocket.Dispose(); } catch { }
            _listenSocket = null;
            _acceptCancel?.Dispose();
            _acceptCancel = null;
        }
        if (_socketPath != null && IsPrimary)
        {
            try { if (File.Exists(_socketPath)) File.Delete(_socketPath); } catch { }
        }

        if (_lockFile != null)
        {
            _lockFile.Dispose(); // releasing the stream releases the exclusive file handle
            _lockFile = null;
        }

        if (_mutex != null)
        {
            try { if (IsPrimary) _mutex.ReleaseMutex(); } catch { /* not owned / already released */ }
            _mutex.Dispose();
            _mutex = null;
        }
    }
}
