using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using OpenTabletArtist.Services;

namespace OpenTabletArtist;

public partial class App : Application
{
    // Hold a reference so the tray icon isn't garbage-collected (#72).
    private AppTray? _tray;

    public override void Initialize()
    {
        // The macOS app-menu title + about-panel name. Without this Avalonia shows "Avalonia Application".
        // No effect on Windows/Linux. Set before XAML load so it's in place when the native menu is built.
        Name = "OpenTabletArtist";
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Apply the saved Light/Dark/System theme before the window is shown (#139).
        ThemeService.ApplySaved();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Closing the window hides it to the tray and the app keeps running, so we own exit
            // explicitly (the tray's Quit calls Shutdown). (#72)
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var window = new MainWindow();
            AttachMainWindow(
                window,
                w => desktop.MainWindow = w,
                () => desktop.MainWindow,
                Program.LaunchInBackground);

            if (window.DataContext is ViewModels.MainViewModel vm)
                _tray = new AppTray(desktop, window, vm.Connection, vm.DeviceData, vm.SettingsCoordinator,
                    vm.ResolveUnsavedSettingsAsync, vm.CloseSessionAsync, vm.PrepareDaemonStopAsync,
                    vm.Presets, vm.ProfileSwitch);

            // Remove the tray icon as part of a clean exit, so it doesn't ghost in the notification
            // area after Quit (Windows only clears an orphaned icon on hover otherwise). (#58)
            desktop.Exit += (_, _) => _tray?.Dispose();

            // When a second instance is launched, it signals this (primary) one to surface instead of
            // opening a duplicate window (#191). The signal arrives off the UI thread — marshal first.
            Program.Instance.ListenForActivation(() =>
                Dispatcher.UIThread.Post(window.BringToFront));
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Attaches <paramref name="window"/> to the desktop lifetime (#381). On normal launches, assigns
    /// <c>MainWindow</c> and shows it immediately; for <c>--background</c>, defers assigning
    /// <c>MainWindow</c> until the dispatcher loop is active because Avalonia's
    /// <c>ClassicDesktopStyleApplicationLifetime.StartCore</c> unconditionally calls
    /// <c>MainWindow?.Show()</c> right after <see cref="OnFrameworkInitializationCompleted"/> returns.
    /// </summary>
    internal static void AttachMainWindow(
        Window window,
        Action<Window> assignMainWindow,
        Func<Window?> getMainWindow,
        bool launchInBackground)
    {
        if (!launchInBackground)
        {
            assignMainWindow(window);
            window.Show();
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (getMainWindow() is null)
                assignMainWindow(window);
        }, DispatcherPriority.Background);
    }
}
