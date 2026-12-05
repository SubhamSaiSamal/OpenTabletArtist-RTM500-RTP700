using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTabletArtist.Domain;

namespace OpenTabletArtist.Services;

/// <summary>What the Presets page needs from per-app switching (an interface so the page is testable
/// without a desktop or disk).</summary>
public interface IAppAutoSwitch
{
    /// <summary>Whether this platform can tell which application is focused.</summary>
    bool IsSupported { get; }

    /// <summary>The master switch.</summary>
    bool Enabled { get; set; }

    /// <summary>The applications a preset loads for.</summary>
    IReadOnlyList<string> AppsFor(string preset);

    void SetApps(string preset, IEnumerable<string> apps);

    /// <summary>Carry a preset's applications to its new name.</summary>
    void RenamePreset(string oldName, string newName);

    void RemovePreset(string preset);

    /// <summary>The most recent application to have had focus that was not this one, as a name to show
    /// when asking which application a preset is for. Null until one has been seen.</summary>
    string? LastOtherApp { get; }
}

/// <summary>
/// Loads a preset when the application it is linked to takes focus: Krita's bindings while Krita is in
/// front, Photoshop's while Photoshop is, without a hotkey or a trip to the tray.
/// </summary>
/// <remarks>
/// <para>
/// A rule is "this preset, for these applications", stored beside the app's other preferences. The
/// presets themselves are untouched, and a preset with no applications is simply never loaded this way.
/// When no rule names the focused application nothing happens: the last preset stays, as it would have
/// with a hotkey.
/// </para>
/// <para>
/// It never asks a question. A hotkey press that would discard unsaved changes gets a Save / Discard
/// prompt; a window coming to the front must not, so an automatic load that has something to lose is
/// skipped, and says so once on the HUD.
/// </para>
/// </remarks>
public sealed class AppAutoSwitchService : IAppAutoSwitch, IDisposable
{
    private readonly ForegroundAppWatcher _watcher;
    private readonly ProfileSwitchService _switch;
    private readonly IConnectionState _connection;
    private readonly Func<string?> _presetDirectory;
    private readonly AutoSwitchDecider _decider = new();
    private readonly int _ownProcessId = Environment.ProcessId;
    private string? _loadedPreset;

    public AppAutoSwitchService(ForegroundAppWatcher watcher, ProfileSwitchService profileSwitch,
        IConnectionState connection, Func<string?> presetDirectory)
    {
        _watcher = watcher;
        _switch = profileSwitch;
        _connection = connection;
        _presetDirectory = presetDirectory;
        _watcher.Changed += OnForeground;
        _switch.Switched += OnSwitched;
        if (Enabled) _watcher.Start();
    }

    public bool IsSupported => _watcher.IsSupported;

    public string? LastOtherApp { get; private set; }

    public bool Enabled
    {
        get => AppSettings.Get(AppAutoSwitchRules.EnabledKey) == "true";
        set
        {
            AppSettings.Set(AppAutoSwitchRules.EnabledKey, value ? "true" : "false");
            _decider.Reset();
            if (value) _watcher.Start();
            else _watcher.Stop();
        }
    }

    public IReadOnlyList<string> AppsFor(string preset) =>
        AppAutoSwitchRules.ParseList(AppSettings.Get(AppAutoSwitchRules.AppsKey(preset)));

    public void SetApps(string preset, IEnumerable<string> apps)
    {
        var list = AppAutoSwitchRules.ParseList(AppAutoSwitchRules.FormatStored(apps));
        if (list.Count == 0) AppSettings.Remove(AppAutoSwitchRules.AppsKey(preset));
        else AppSettings.Set(AppAutoSwitchRules.AppsKey(preset), AppAutoSwitchRules.FormatStored(list));
        _decider.Reset(); // a new rule applies to the application already in front
    }

    public void RenamePreset(string oldName, string newName)
    {
        var apps = AppsFor(oldName);
        AppSettings.Remove(AppAutoSwitchRules.AppsKey(oldName));
        if (apps.Count > 0) SetApps(newName, apps);
        if (string.Equals(_loadedPreset, oldName, StringComparison.OrdinalIgnoreCase)) _loadedPreset = newName;
    }

    public void RemovePreset(string preset) => AppSettings.Remove(AppAutoSwitchRules.AppsKey(preset));

    private void OnSwitched(string? preset) => _loadedPreset = preset;

    /// <summary>The rules whose preset still exists, in name order so the result is the same every time.
    /// A rule left behind by a preset deleted outside the app is ignored, not followed to a failure.</summary>
    private List<(string Preset, IReadOnlyList<string> Apps)> Rules()
    {
        var directory = _presetDirectory();
        var rules = new List<(string, IReadOnlyList<string>)>();
        foreach (var key in AppSettings.Keys(AppAutoSwitchRules.AppsKeyPrefix).OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
        {
            var preset = key[AppAutoSwitchRules.AppsKeyPrefix.Length..];
            if (preset.Length == 0) continue;
            if (!string.IsNullOrEmpty(directory) && !File.Exists(Path.Combine(directory, preset + ".json"))) continue;
            var apps = AppAutoSwitchRules.ParseList(AppSettings.Get(key));
            if (apps.Count > 0) rules.Add((preset, apps));
        }
        return rules;
    }

    private void OnForeground(ForegroundApp? app)
    {
        bool isSelf = app is not null && app.ProcessId == _ownProcessId;
        if (app is not null && !isSelf) LastOtherApp = app.DisplayName;
        if (!Enabled) return;

        var preset = app is null || isSelf ? null : AppAutoSwitchRules.Match(Rules(), app.Names);
        var target = _decider.Observe(
            app is null ? null : (app.ProcessId, app.DisplayName), isSelf, preset, _loadedPreset);
        if (target is null || !_connection.IsConnected) return;

        _ = _switch.SwitchToAsync(target, automatic: true);
    }

    public void Dispose()
    {
        _watcher.Changed -= OnForeground;
        _switch.Switched -= OnSwitched;
        _watcher.Dispose();
    }
}
