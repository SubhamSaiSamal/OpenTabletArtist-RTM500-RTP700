using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

namespace OpenTabletArtist.UiTests;

public class AppStartupTests
{
    [AvaloniaFact]
    public void AttachMainWindow_BackgroundLaunch_DefersMainWindowAndKeepsWindowHidden()
    {
        var window = new Window { Width = 400, Height = 300 };
        Window? mainWindow = null;

        try
        {
            App.AttachMainWindow(window, w => mainWindow = w, () => mainWindow, launchInBackground: true);

            // Must remain null synchronously so ClassicDesktopStyleApplicationLifetime.StartCore's
            // ShowMainWindow() does not auto-show the window on startup (#381).
            Assert.Null(mainWindow);
            Assert.False(window.IsVisible);

            // Once the dispatcher loop runs, MainWindow is populated without showing the window.
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
            Assert.Same(window, mainWindow);
            Assert.False(window.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AttachMainWindow_ForegroundLaunch_AssignsAndShowsImmediately()
    {
        var window = new Window { Width = 400, Height = 300 };
        Window? mainWindow = null;

        try
        {
            App.AttachMainWindow(window, w => mainWindow = w, () => mainWindow, launchInBackground: false);

            Assert.Same(window, mainWindow);
            Assert.True(window.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }
}
