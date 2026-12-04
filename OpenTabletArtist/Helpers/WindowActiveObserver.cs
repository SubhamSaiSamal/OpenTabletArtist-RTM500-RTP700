using System;
using Avalonia;
using Avalonia.Controls;

namespace OpenTabletArtist.Helpers;

/// <summary>
/// Watches the hosting <see cref="Window"/>'s visibility and minimized state while a control is attached
/// to a visual tree, notifying the control when the host becomes hidden or minimized so animations,
/// timers, and live debug streams pause cleanly in the tray.
/// </summary>
internal sealed class WindowActiveObserver
{
    private readonly Action<bool> _onChanged;
    private Window? _window;

    public bool IsActive { get; private set; } = true;

    public WindowActiveObserver(Action<bool> onChanged) => _onChanged = onChanged;

    public void Attach(Visual visual)
    {
        Detach();
        _window = TopLevel.GetTopLevel(visual) as Window;
        if (_window != null)
            _window.PropertyChanged += OnWindowPropertyChanged;
        UpdateState(notify: false);
    }

    public void Detach()
    {
        if (_window != null)
        {
            _window.PropertyChanged -= OnWindowPropertyChanged;
            _window = null;
        }
        IsActive = true;
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Visual.IsVisibleProperty || e.Property == Window.WindowStateProperty)
            UpdateState(notify: true);
    }

    private void UpdateState(bool notify)
    {
        bool next = _window is null || (_window.IsVisible && _window.WindowState != WindowState.Minimized);
        if (next == IsActive) return;
        IsActive = next;
        if (notify) _onChanged(next);
    }
}
