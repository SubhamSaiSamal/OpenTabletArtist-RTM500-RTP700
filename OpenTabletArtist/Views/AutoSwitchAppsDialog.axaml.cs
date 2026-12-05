using Avalonia.Controls;
using Avalonia.Input;
using OpenTabletArtist.Services;
using OpenTabletArtist.ViewModels;

namespace OpenTabletArtist.Views;

/// <summary>
/// Modal picker for linking applications to a preset for automatic switching: combines
/// clickable predefined apps (Krita, Photoshop, etc.), the last focused app, and free-form text.
/// Returns the comma-separated application list on Save, or null on Cancel / Escape / close.
/// </summary>
public partial class AutoSwitchAppsDialog : Window
{
    private readonly TaskCompletionSource<string?> _resultTcs = new();

    public AutoSwitchAppsDialog() => InitializeComponent();   // designer

    public AutoSwitchAppsDialog(AutoSwitchAppsViewModel vm)
    {
        InitializeComponent();
        ShellPenFeedback.DisableOnOpen(this);
        DataContext = vm;
        vm.CloseRequested += OnCloseRequested;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                vm.CancelDialogCommand.Execute(null);
                e.Handled = true;
            }
        };
    }

    private void OnCloseRequested()
    {
        if (DataContext is AutoSwitchAppsViewModel vm)
            _resultTcs.TrySetResult(vm.Result);
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _resultTcs.TrySetResult((DataContext as AutoSwitchAppsViewModel)?.Result);
    }

    /// <summary>Open the dialog modally over <paramref name="owner"/> and return the edited app list.</summary>
    public static async Task<string?> ShowAsync(
        Window owner,
        string presetName,
        string currentApps = "",
        string? lastOtherApp = null,
        IReadOnlyDictionary<string, string>? otherPresetApps = null)
    {
        var vm = new AutoSwitchAppsViewModel(presetName, currentApps, lastOtherApp, otherPresetApps);
        var dialog = new AutoSwitchAppsDialog(vm);
        await dialog.ShowDialog(owner);
        return await dialog._resultTcs.Task;
    }
}
