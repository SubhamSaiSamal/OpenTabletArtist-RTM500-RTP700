using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OpenTabletDriver.Desktop;
using OpenTabletDriver.Desktop.Profiles;
using OpenTabletDriver.Desktop.Reflection;
using OpenTabletArtist.Domain;
using OpenTabletArtist.Services;
using OpenTabletArtist.ViewModels;
using OtdInterop;
using Xunit;

namespace OpenTabletArtist.Tests;

[Collection("AppSettingsFile")]
public class PresetAppPersistenceTests
{
    private const string TabletName = "Test Preset Persistence Tablet";

    private static IDisposable PreserveAppSettings(params string[] keys)
    {
        var saved = keys.ToDictionary(k => k, AppSettings.Get, StringComparer.Ordinal);
        foreach (var k in keys) AppSettings.Remove(k);
        return new RestoreScope(saved);
    }

    private sealed class RestoreScope(Dictionary<string, string?> saved) : IDisposable
    {
        public void Dispose()
        {
            foreach (var (key, value) in saved)
            {
                if (value == null) AppSettings.Remove(key);
                else AppSettings.Set(key, value);
            }
        }
    }

    [Fact]
    public async Task TabletDetailViewModel_DefaultAppSettings_PersistsTouchStripAndButtonTabs_AcrossRestart()
    {
        using var _ = PreserveAppSettings(
            $"TabletButtonApp:{TabletName}",
            $"PenButtonApp:{TabletName}",
            $"WheelApp:{TabletName}:0");

        var settings = new Settings
        {
            Profiles = new ProfileCollection
            {
                new Profile
                {
                    Tablet = TabletName,
                    OutputMode = new PluginSettingStore("OpenTabletDriver.Desktop.Output.AbsoluteMode")
                    {
                        Path = "OpenTabletDriver.Desktop.Output.AbsoluteMode",
                    },
                    BindingSettings = new BindingSettings
                    {
                        AuxButtons = new PluginSettingStoreCollection { null!, null!, null!, null! },
                        PenButtons = new PluginSettingStoreCollection { null!, null! },
                        WheelBindings =
                        {
                            new WheelBindingSettings
                            {
                                StepSize = 45,
                                ClockwiseActivationThreshold = 45,
                                CounterClockwiseActivationThreshold = 45,
                            },
                        },
                    },
                },
            },
        };

        TabletDetailViewModel CreateVm() => new(
            settings.Profiles.First(),
            settings,
            applyAction: _ => Task.FromResult(SettingsApplyOutcome.Live));

        var vm = CreateVm();

        var wheel = Assert.Single(vm.Wheels);
        var browserTab = wheel.AppTabs.First(t => t.Key == "browser");
        browserTab.PickCommand.Execute(browserTab);
        var fineScroll = wheel.AppPairPresets.First(p => p.Pair.Id == "web-pair-smooth");
        await fineScroll.PickCommand.ExecuteAsync(fineScroll);

        var genTab = vm.TabletButtonAppTabs.First(t => t.Key == "general");
        genTab.PickCommand.Execute(genTab);
        var readerDocs = vm.TabletButtonPresets.First(p => p.Preset.Id == "tab-system");
        await readerDocs.PickCommand.ExecuteAsync(readerDocs);

        var penPsTab = vm.PenButtonAppTabs.First(t => t.Key == "photoshop");
        penPsTab.PickCommand.Execute(penPsTab);
        var psPen = vm.PenButtonPresets.First(p => p.Preset.Id == "pen-ps-erase-picker");
        await psPen.PickCommand.ExecuteAsync(psPen);

        var restarted = CreateVm();

        var restartedWheel = Assert.Single(restarted.Wheels);
        Assert.True(restartedWheel.AppTabs.First(t => t.Key == "browser").IsSelected);
        Assert.False(restartedWheel.AppTabs.First(t => t.Key == "krita").IsSelected);
        Assert.True(restartedWheel.AppPairPresets.First(p => p.Pair.Id == "web-pair-smooth").IsSelected);

        Assert.True(restarted.TabletButtonAppTabs.First(t => t.Key == "general").IsSelected);
        Assert.False(restarted.TabletButtonAppTabs.First(t => t.Key == "krita").IsSelected);
        Assert.True(restarted.TabletButtonPresets.First(p => p.Preset.Id == "tab-system").IsSelected);

        Assert.True(restarted.PenButtonAppTabs.First(t => t.Key == "photoshop").IsSelected);
        Assert.False(restarted.PenButtonAppTabs.First(t => t.Key == "krita").IsSelected);
        Assert.True(restarted.PenButtonPresets.First(p => p.Preset.Id == "pen-ps-erase-picker").IsSelected);
    }

    [Fact]
    public void BindingEditorViewModel_AppSettings_PersistsScrollAppTab_AcrossDialogOpens()
    {
        using var _ = PreserveAppSettings("ScrollDialogApp");

        var opts = new BindingEditorOptions(AllowMouse: true, AllowScroll: true);
        var first = new BindingEditorViewModel(
            AuxBinding.Unbound, "Slide Down", opts,
            readPreference: AppSettings.Get, writePreference: AppSettings.Set)
        {
            SelectedTabIndex = BindingEditorViewModel.ScrollTab,
        };

        var browserTab = first.ScrollAppTabs.First(t => t.Key == "browser");
        first.PickScrollAppTabCommand.Execute(browserTab);
        var stdDown = first.ScrollAppActions.First(a => a.Action.Id == "web-scroll-down-1");
        first.PickScrollAppActionCommand.Execute(stdDown);
        first.SaveCommand.Execute(null);
        Assert.NotNull(first.Result);

        var reopened = new BindingEditorViewModel(
            first.Result!, "Slide Down", opts,
            readPreference: AppSettings.Get, writePreference: AppSettings.Set);

        Assert.True(reopened.ScrollAppTabs.First(t => t.Key == "browser").IsSelected);
        Assert.False(reopened.ScrollAppTabs.First(t => t.Key == "krita").IsSelected);
        Assert.True(reopened.ScrollAppActions.First(a => a.Action.Id == "web-scroll-down-1").IsSelected);

        var unbound = new BindingEditorViewModel(
            AuxBinding.Unbound, "Slide Up", opts,
            readPreference: AppSettings.Get, writePreference: AppSettings.Set);
        Assert.True(unbound.ScrollAppTabs.First(t => t.Key == "browser").IsSelected);
    }
}
