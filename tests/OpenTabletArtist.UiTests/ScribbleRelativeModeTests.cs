using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Newtonsoft.Json.Linq;
using OpenTabletArtist.Controls;
using OpenTabletArtist.Domain;
using OpenTabletArtist.Services;
using OpenTabletArtist.Tests;
using OpenTabletArtist.ViewModels;
using OpenTabletArtist.Views;
using OpenTabletDriver.Desktop.Profiles;
using OpenTabletDriver.Desktop.Reflection;
using OtdInterop;
using Xunit;

namespace OpenTabletArtist.UiTests;

public class ScribbleRelativeModeTests
{
    private sealed class NoopDebugSession : IDaemonDebugSession
    {
#pragma warning disable CS0067
        public event Action<JObject>? DeviceReport;
#pragma warning restore CS0067
        public Task SetTabletDebugAsync(bool enabled) => Task.CompletedTask;
    }

    private static (Window Window, TestView View, TestViewModel Vm, PenTestCanvas Canvas) OpenRelativeScribble()
    {
        var profile = new Profile
        {
            Tablet = "Huion RTM-500",
            OutputMode = new PluginSettingStore(OutputModePaths.NativeRelativeModePath)
            {
                Path = OutputModePaths.NativeRelativeModePath
            }
        };
        var data = new FakeDeviceData { Profiles = [new ProfileItem(profile, IsDetected: true, LastSeen: null)] };
        var vm = new TestViewModel(new NoopDebugSession(), data);
        data.RaiseDataLoaded();
        var view = new TestView { DataContext = vm };
        var window = new Window { Width = 800, Height = 600, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var canvas = view.GetVisualDescendants().OfType<PenTestCanvas>().Single();
        return (window, view, vm, canvas);
    }

    private static int DarkInkPixels(PenTestCanvas canvas)
    {
        var (bgra, _, _) = canvas.Snapshot()!.Value;
        var count = 0;
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            // Canvas clears to #F5F5F0 (B=0xF0, G=0xF5, R=0xF5); ink is dark (#222222).
            if (bgra[i] < 0x80 && bgra[i + 1] < 0x80 && bgra[i + 2] < 0x80)
                count++;
        }
        return count;
    }

    [AvaloniaFact]
    public void RelativeMode_PaintsStrokesUsingPointerPositionAndDriverPressure()
    {
        var (window, view, vm, canvas) = OpenRelativeScribble();
        try
        {
            Assert.False(vm.DriverCanvasDisabled);
            Assert.True(vm.UsesPointerPosition);

            view.SetPointerNormalized(0.25, 0.5);
            vm.OnDriverSample(new PenSample(0, 0, 1000, 1000, 0.75, 10, -5, 0, IsDown: true));
            view.SetPointerNormalized(0.65, 0.5);
            vm.OnDriverSample(new PenSample(0, 0, 2000, 1000, 0.75, 10, -5, 0, IsDown: true));
            vm.PublishReadouts();

            Assert.True(DarkInkPixels(canvas) > 0, "Expected dark brush strokes on the canvas in Relative mode.");
            Assert.NotEqual("—", vm.CanvasText);

            // Moving pointer out of bounds breaks the stroke without painting.
            view.SetPointerNormalized(1.5, 0.5);
            var before = DarkInkPixels(canvas);
            vm.OnDriverSample(new PenSample(0, 0, 3000, 1000, 0.9, 0, 0, 0, IsDown: true));
            Assert.Equal(before, DarkInkPixels(canvas));
        }
        finally
        {
            window.Close();
            vm.Dispose();
        }
    }
}
