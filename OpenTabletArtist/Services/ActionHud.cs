using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Threading;
using Newtonsoft.Json.Linq;
using OpenTabletArtist.Domain;
using OpenTabletDriver.Desktop.Profiles;
using OtdInterop;

namespace OpenTabletArtist.Services;

/// <summary>
/// The optional on-screen HUD: a small pill that names a tablet action as it happens (an express key
/// pressed, a group of buttons switched off). Off unless the artist turns it on, and every caller goes
/// through <see cref="Show"/>, so "off" is decided in one place.
/// </summary>
public static class ActionHud
{
    /// <summary>The master switch. Default off.</summary>
    public const string EnabledKey = "Hud:Enabled";

    /// <summary>Whether express-key presses are announced. Default on, and only meaningful while the HUD
    /// itself is on. Separate because it is the one part with a running cost: see <see cref="ExpressKeyHud"/>.</summary>
    public const string ExpressKeysKey = "Hud:ExpressKeys";

    /// <summary>What actually puts a pill on screen. The app sets it at startup; a test or a headless
    /// host leaves it null and nothing is shown.</summary>
    public static Action<string, string>? Presenter { get; set; }

    /// <summary>Raised when either switch changes, so the express-key listener can start or stop.</summary>
    public static event Action? SettingsChanged;

    public static bool Enabled
    {
        get => AppSettings.Get(EnabledKey) == "true";
        set { AppSettings.Set(EnabledKey, value ? "true" : "false"); SettingsChanged?.Invoke(); }
    }

    public static bool ExpressKeys
    {
        get => AppSettings.Get(ExpressKeysKey) != "false";
        set { AppSettings.Set(ExpressKeysKey, value ? "true" : "false"); SettingsChanged?.Invoke(); }
    }

    /// <summary>Whether the express-key listener should be running.</summary>
    public static bool WantsExpressKeys => Enabled && ExpressKeys;

    /// <summary>Show a pill, if the HUD is on. Safe from any thread.</summary>
    public static void Show(string message, string iconKey = "IconButtonPointer")
    {
        if (!Enabled || Presenter is not { } present) return;
        if (Dispatcher.UIThread.CheckAccess()) present(message, iconKey);
        else Dispatcher.UIThread.Post(() => present(message, iconKey));
    }
}

/// <summary>
/// Announces express-key presses on the HUD.
/// </summary>
/// <remarks>
/// <para>
/// The app is not in the path of a button press: the daemon runs the binding itself. The only way to know
/// a button went down is the daemon's device-report stream, the one the Scribble and Diagnostics pages
/// switch on while they are open. This keeps it on for as long as the HUD option is, which is why the
/// option exists separately and says so: while the pen is moving the daemon sends every report across,
/// and each one is looked at here.
/// </para>
/// <para>
/// What it looks at is kept to the least possible. A pen report is dismissed on one property lookup, off
/// the UI thread; only an auxiliary-button report whose state differs from the last one reaches the UI
/// thread at all.
/// </para>
/// <para>
/// The stream is reference-counted in the daemon client, so holding it here does not stop a page that
/// also wants it from switching it on and off, and the count is reset when the connection drops, which is
/// why this re-asserts on every data load.
/// </para>
/// </remarks>
public sealed class ExpressKeyHud : IDisposable
{
    private readonly IDaemonDebugSession _daemon;
    private readonly ISettingsCoordinator _settings;
    private readonly IDeviceData _device;
    private readonly IConnectionState _connection;
    private readonly object _gate = new();
    private readonly Dictionary<string, bool[]> _last = new(StringComparer.OrdinalIgnoreCase);
    private bool _holding;   // we hold a reference on the daemon's debug stream
    private bool _busy;
    private bool _disposed;

    public ExpressKeyHud(IDaemonDebugSession daemon, ISettingsCoordinator settings, IDeviceData device,
        IConnectionState connection)
    {
        _daemon = daemon;
        _settings = settings;
        _device = device;
        _connection = connection;
        ActionHud.SettingsChanged += Reconcile;
        _device.DataLoaded += Reconcile;
        _connection.PropertyChanged += OnConnectionChanged;
        Reconcile();
    }

    private void OnConnectionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IConnectionState.IsConnected)) return;
        if (!_connection.IsConnected)
        {
            // The client forgot every reference when the pipe went; so must we, or the next connection
            // would think the stream is already on.
            _holding = false;
            _daemon.DeviceReport -= OnDeviceReport;
            lock (_gate) _last.Clear();
        }
        else Reconcile();
    }

    private void Reconcile() => _ = ReconcileAsync();

    private async Task ReconcileAsync()
    {
        if (_busy || _disposed) return;
        _busy = true;
        try
        {
            bool want = ActionHud.WantsExpressKeys && _connection.IsConnected;
            if (want && !_holding)
            {
                await _daemon.SetTabletDebugAsync(true);
                _holding = true;
                _daemon.DeviceReport -= OnDeviceReport;
                _daemon.DeviceReport += OnDeviceReport;
            }
            else if (!want && _holding)
            {
                _daemon.DeviceReport -= OnDeviceReport;
                _holding = false;
                lock (_gate) _last.Clear();
                await _daemon.SetTabletDebugAsync(false);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Couldn't switch the express-key HUD's report stream.", ex);
        }
        finally { _busy = false; }
    }

    private void OnDeviceReport(JObject data)
    {
        // Runs on the RPC thread for every report. The common case, a pen report, leaves on this line.
        if (!DeviceReportSample.TryParseAuxButtons(data, out var states)) return;

        var tablet = data["Tablet"]?["Properties"]?["Name"]?.ToString() ?? "";
        int[] pressed;
        lock (_gate)
        {
            _last.TryGetValue(tablet, out var before);
            pressed = NewlyPressed(before, states);
            _last[tablet] = states;
        }
        if (pressed.Length == 0) return;
        Dispatcher.UIThread.Post(() => Announce(tablet, pressed));
    }

    /// <summary>The buttons that are down now and were not before, as zero-based indices. Pure.</summary>
    internal static int[] NewlyPressed(bool[]? before, bool[] now)
    {
        var pressed = new List<int>();
        for (int i = 0; i < now.Length; i++)
            if (now[i] && !(before is not null && i < before.Length && before[i]))
                pressed.Add(i);
        return pressed.ToArray();
    }

    private void Announce(string tablet, int[] pressed)
    {
        var profile = _settings.CurrentSettings?.Profiles.FirstOrDefault(p =>
            tablet.Length == 0 || string.Equals(p.Tablet, tablet, StringComparison.OrdinalIgnoreCase));
        // Several at once (a chord of buttons) reads as one line.
        ActionHud.Show(string.Join("   ", pressed.Select(i => Describe(profile, i))));
    }

    /// <summary>"B3  Ctrl+Z": the button as the Buttons tab numbers it, and what it is bound to. A button
    /// with nothing on it still gets its name, so the HUD doubles as a way to find out which is which.</summary>
    internal static string Describe(Profile? profile, int index)
    {
        var name = $"B{index + 1}";
        var stores = profile?.BindingSettings?.AuxButtons;
        if (stores is null || index >= stores.Count || stores[index] is not { } store) return name;
        var binding = AuxKeyBinding.ReadBinding(store);
        return binding is { IsBound: true } ? $"{name}  {AuxKeyBinding.Describe(binding)}" : name;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ActionHud.SettingsChanged -= Reconcile;
        _device.DataLoaded -= Reconcile;
        _connection.PropertyChanged -= OnConnectionChanged;
        _daemon.DeviceReport -= OnDeviceReport;
        if (_holding)
        {
            _holding = false;
            _ = ReleaseAsync();
        }
    }

    private async Task ReleaseAsync()
    {
        try { await _daemon.SetTabletDebugAsync(false); } catch { /* shutting down */ }
    }
}
