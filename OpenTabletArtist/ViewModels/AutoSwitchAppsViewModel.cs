using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTabletArtist.Domain;

namespace OpenTabletArtist.ViewModels;

/// <summary>A clickable predefined application chip in <see cref="AutoSwitchAppsViewModel"/>.</summary>
public partial class PredefinedAutoSwitchAppOption : ObservableObject
{
    public PredefinedAutoSwitchAppOption(
        PredefinedAutoSwitchApp app,
        ICommand toggleCommand,
        string? claimedByPreset)
    {
        App = app;
        ToggleCommand = toggleCommand;
        ClaimedByPreset = claimedByPreset;
    }

    public PredefinedAutoSwitchApp App { get; }
    public ICommand ToggleCommand { get; }
    public string? ClaimedByPreset { get; }
    public string DisplayName => App.DisplayName;
    public string RuleName => App.RuleName;
    public bool IsClaimedElsewhere => !string.IsNullOrEmpty(ClaimedByPreset);

    public string ToolTipText => IsClaimedElsewhere
        ? $"{App.Description} — already linked to \"{ClaimedByPreset}\""
        : App.Description;

    [ObservableProperty] private bool _isSelected;
}

/// <summary>
/// View model for linking applications to a preset for automatic switching: offers one-click
/// predefined creative/desktop apps (Krita, Photoshop, etc.), the most recently focused app,
/// and a comma-separated input box.
/// </summary>
public partial class AutoSwitchAppsViewModel : ObservableObject
{
    private readonly IReadOnlyDictionary<string, string> _otherPresetApps;

    public string PresetName { get; }
    public string Title => $"Auto-switch to \"{PresetName}\"";
    public string? LastOtherApp { get; }
    public bool HasLastOtherApp => !string.IsNullOrEmpty(LastOtherApp);
    public IReadOnlyList<PredefinedAutoSwitchAppOption> PredefinedApps { get; }

    [ObservableProperty] private string _appsText = "";
    [ObservableProperty] private bool _isLastOtherAppSelected;

    /// <summary>Set on Save; null when cancelled or closed.</summary>
    public string? Result { get; private set; }

    public event Action? CloseRequested;

    public AutoSwitchAppsViewModel(
        string presetName,
        string currentApps = "",
        string? lastOtherApp = null,
        IReadOnlyDictionary<string, string>? otherPresetApps = null)
    {
        PresetName = presetName;
        LastOtherApp = string.IsNullOrWhiteSpace(lastOtherApp) ? null : lastOtherApp.Trim();
        _otherPresetApps = otherPresetApps ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        PredefinedApps = AppAutoSwitchRules.PredefinedApps
            .Select(app =>
            {
                _otherPresetApps.TryGetValue(AppAutoSwitchRules.Normalize(app.RuleName), out var owner);
                return new PredefinedAutoSwitchAppOption(app, TogglePredefinedAppCommand, owner);
            })
            .ToList();

        _appsText = currentApps ?? "";
        SyncSelection();
    }

    public string? ConflictText
    {
        get
        {
            foreach (var app in AppAutoSwitchRules.ParseList(AppsText))
            {
                if (_otherPresetApps.TryGetValue(AppAutoSwitchRules.Normalize(app), out var other))
                {
                    return $"\"{app}\" is already linked to \"{other}\". "
                           + "Saving will ask you to unlink it there first.";
                }
            }
            return null;
        }
    }

    public bool HasConflict => !string.IsNullOrEmpty(ConflictText);

    partial void OnAppsTextChanged(string value)
    {
        SyncSelection();
        OnPropertyChanged(nameof(ConflictText));
        OnPropertyChanged(nameof(HasConflict));
    }

    [RelayCommand]
    private void TogglePredefinedApp(PredefinedAutoSwitchAppOption? option)
    {
        if (option is null) return;
        ToggleRuleName(option.RuleName);
    }

    [RelayCommand]
    private void ToggleLastOtherApp()
    {
        if (string.IsNullOrEmpty(LastOtherApp)) return;
        ToggleRuleName(LastOtherApp);
    }

    [RelayCommand]
    private void ClearApps() => AppsText = "";

    [RelayCommand]
    private void Save()
    {
        Result = AppsText ?? "";
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void CancelDialog()
    {
        Result = null;
        CloseRequested?.Invoke();
    }

    private void ToggleRuleName(string ruleName)
    {
        var targetNorm = AppAutoSwitchRules.Normalize(ruleName);
        if (targetNorm.Length == 0) return;

        var list = AppAutoSwitchRules.ParseList(AppsText).ToList();
        int idx = list.FindIndex(a => AppAutoSwitchRules.Normalize(a) == targetNorm);
        if (idx >= 0) list.RemoveAt(idx);
        else list.Add(ruleName);

        AppsText = AppAutoSwitchRules.FormatDisplay(list);
    }

    private void SyncSelection()
    {
        var selected = new HashSet<string>(
            AppAutoSwitchRules.ParseList(AppsText).Select(AppAutoSwitchRules.Normalize),
            StringComparer.Ordinal);

        foreach (var item in PredefinedApps)
            item.IsSelected = selected.Contains(AppAutoSwitchRules.Normalize(item.RuleName));

        IsLastOtherAppSelected = !string.IsNullOrEmpty(LastOtherApp)
            && selected.Contains(AppAutoSwitchRules.Normalize(LastOtherApp));
    }
}
