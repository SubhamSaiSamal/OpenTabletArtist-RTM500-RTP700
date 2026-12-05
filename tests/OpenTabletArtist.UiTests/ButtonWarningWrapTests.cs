using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenTabletDriver.Desktop;
using OpenTabletDriver.Desktop.Profiles;
using OpenTabletDriver.Desktop.Reflection;
using OpenTabletArtist.Controls;
using OpenTabletArtist.Domain;
using OpenTabletArtist.ViewModels;
using OpenTabletArtist.Views;
using OtdInterop;

namespace OpenTabletArtist.UiTests;

public class ButtonWarningWrapTests
{
    [AvaloniaFact]
    public void ExpressKeyWarning_WrapsInsideTwoColumnCard_WithoutHorizontalClipping()
    {
        var profile = new Profile
        {
            Tablet = "Huion RTM-500",
            OutputMode = new PluginSettingStore("VoiDPlugins.OutputMode.WinInkAbsoluteMode")
            {
                Path = "VoiDPlugins.OutputMode.WinInkAbsoluteMode",
            },
            BindingSettings = new BindingSettings
            {
                AuxButtons =
                [
                    AuxKeyBinding.MakeMouseBinding("Right"),
                    AuxKeyBinding.MakeMouseBinding("Middle"),
                    null!,
                    null!,
                ],
                PenButtons = [null!, null!],
            },
        };
        var settings = new Settings { Profiles = new ProfileCollection { profile } };
        var vm = new TabletDetailViewModel(
            profile,
            settings,
            applyAction: _ => Task.FromResult(SettingsApplyOutcome.Live));

        var view = new TabletDetailView { DataContext = vm };
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        window.Show();
        view.FindControl<RadioButton>("ButtonsTab")!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        window.Measure(new Size(1000, 700));
        window.Arrange(new Rect(0, 0, 1000, 700));
        Dispatcher.UIThread.RunJobs();

        string expected = BindingSafety.Message(BindingHazard.MouseClickUnderWindowsInk)!;
        var warnings = view.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.Text == expected && t.IsEffectivelyVisible)
            .ToList();

        Assert.Equal(2, warnings.Count);
        foreach (var warning in warnings)
        {
            var card = warning.FindAncestorOfType<Entity>();
            Assert.NotNull(card);
            Assert.True(warning.Bounds.Width > 0 && warning.Bounds.Width <= card!.Bounds.Width,
                $"Warning width {warning.Bounds.Width} exceeded card width {card.Bounds.Width}");
            Assert.True(warning.Bounds.Height > warning.FontSize * 2,
                $"Warning height {warning.Bounds.Height} did not wrap onto multiple lines");
        }

        window.Close();
    }

    [AvaloniaFact]
    public void ExpressKeyRows_HaveDynamicHeight_ShortRowDoesNotStretchToTallWarningRow()
    {
        var profile = new Profile
        {
            Tablet = "Huion RTM-500",
            OutputMode = new PluginSettingStore("VoiDPlugins.OutputMode.WinInkAbsoluteMode")
            {
                Path = "VoiDPlugins.OutputMode.WinInkAbsoluteMode",
            },
            BindingSettings = new BindingSettings
            {
                AuxButtons =
                [
                    AuxKeyBinding.MakeScrollBinding("Up"),
                    AuxKeyBinding.MakeScrollBinding("Down"),
                    AuxKeyBinding.MakeMouseBinding("Right"),
                    AuxKeyBinding.MakeMouseBinding("Middle"),
                ],
                PenButtons = [null!, null!],
            },
        };
        var settings = new Settings { Profiles = new ProfileCollection { profile } };
        var vm = new TabletDetailViewModel(
            profile,
            settings,
            applyAction: _ => Task.FromResult(SettingsApplyOutcome.Live));

        var view = new TabletDetailView { DataContext = vm };
        var window = new Window { Content = view, Width = 1000, Height = 700 };
        window.Show();
        view.FindControl<RadioButton>("ButtonsTab")!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        window.Measure(new Size(1000, 700));
        window.Arrange(new Rect(0, 0, 1000, 700));
        Dispatcher.UIThread.RunJobs();

        var cards = view.GetVisualDescendants()
            .OfType<Entity>()
            .Where(e => e.Classes.Contains("expressCard") && e.IsEffectivelyVisible)
            .ToList();

        Assert.Equal(4, cards.Count);
        double row1Height = cards[0].Bounds.Height;
        double row2Height = cards[2].Bounds.Height;
        Assert.True(row1Height > 0 && row2Height > 0);
        Assert.Equal(row1Height, cards[1].Bounds.Height, 0.5);
        Assert.Equal(row2Height, cards[3].Bounds.Height, 0.5);
        Assert.True(row1Height < row2Height - 20,
            $"Short row height {row1Height} should be compact instead of matching warning row height {row2Height}");

        window.Close();
    }
}
