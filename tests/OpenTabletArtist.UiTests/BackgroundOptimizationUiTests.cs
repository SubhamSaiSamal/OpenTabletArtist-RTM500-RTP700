using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Newtonsoft.Json.Linq;
using OpenTabletArtist.Controls;
using OpenTabletArtist.Services;
using OpenTabletArtist.Tests;
using OpenTabletArtist.ViewModels;
using OpenTabletArtist.Views;
using OpenTabletDriver.Desktop;
using OpenTabletDriver.Desktop.Profiles;
using OpenTabletDriver.Desktop.Reflection;
using OtdInterop;
using Xunit;

namespace OpenTabletArtist.UiTests;

public class BackgroundOptimizationUiTests
{
    private sealed class RecordingDebugSession : IDaemonDebugSession
    {
        public event Action<JObject>? DeviceReport { add { } remove { } }
        public List<bool> Calls { get; } = new();

        public Task SetTabletDebugAsync(bool enabled)
        {
            Calls.Add(enabled);
            return Task.CompletedTask;
        }
    }

    [AvaloniaFact]
    public void SakuraPetals_PausesTimer_WhenHostWindowIsHiddenOrMinimized()
    {
        var petals = new SakuraPetals();
        var window = new Window
        {
            Width = 400,
            Height = 300,
            RequestedThemeVariant = ThemeService.DarkSakuraVariant,
            Content = petals,
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(petals.IsPetalAnimationRunning);

            window.Hide();
            Dispatcher.UIThread.RunJobs();
            Assert.False(petals.IsPetalAnimationRunning);

            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(petals.IsPetalAnimationRunning);

            window.WindowState = WindowState.Minimized;
            Dispatcher.UIThread.RunJobs();
            Assert.False(petals.IsPetalAnimationRunning);

            window.WindowState = WindowState.Normal;
            Dispatcher.UIThread.RunJobs();
            Assert.True(petals.IsPetalAnimationRunning);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.False(petals.IsPetalAnimationRunning);
    }

    [AvaloniaFact]
    public void DaemonConnectionViewModel_AndDaemonView_OnlyTickWhileVisible()
    {
        var conn = new FakeConnectionState { IsConnected = true };
        using var page = new DaemonViewModel(new DaemonStatusViewModel(conn));
        Assert.False(page.Connection.IsTicking);
        Assert.True(page.Connection.ShowConnectionTiming);

        var view = new DaemonView { DataContext = page };
        var window = new Window { Width = 900, Height = 700, Content = view };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(page.Connection.IsTicking);

            window.Hide();
            Dispatcher.UIThread.RunJobs();
            Assert.False(page.Connection.IsTicking);

            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(page.Connection.IsTicking);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.False(page.Connection.IsTicking);
    }

    [AvaloniaFact]
    public void TabletDetailView_StopsAndResumesLiveDebugStream_WhenHostWindowHides()
    {
        var debug = new RecordingDebugSession();
        var profile = new Profile
        {
            Tablet = "Huion RTM-500",
            OutputMode = new PluginSettingStore("OpenTabletDriver.Desktop.Output.AbsoluteMode")
            {
                Path = "OpenTabletDriver.Desktop.Output.AbsoluteMode",
            },
            BindingSettings = new BindingSettings
            {
                AuxButtons = new PluginSettingStoreCollection { null!, null!, null!, null! },
            },
        };
        var settings = new Settings { Profiles = new ProfileCollection { profile } };
        using var vm = new TabletDetailViewModel(profile, settings, penInput: debug);
        var view = new TabletDetailView { DataContext = vm };
        var window = new Window { Width = 1000, Height = 700, Content = view };

        try
        {
            view.FindControl<RadioButton>("ButtonsTab")!.IsChecked = true;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(true, debug.Calls);
            Assert.True(debug.Calls[^1]);

            window.Hide();
            Dispatcher.UIThread.RunJobs();
            Assert.False(debug.Calls[^1]);

            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(debug.Calls[^1]);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.False(debug.Calls[^1]);
    }
}
