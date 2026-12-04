using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OpenTabletArtist.Helpers;
using OpenTabletArtist.ViewModels;

namespace OpenTabletArtist.Views;

public partial class DaemonView : UserControl
{
    private readonly WindowActiveObserver _hostObserver;

    public DaemonView()
    {
        InitializeComponent();
        _hostObserver = new WindowActiveObserver(SyncPollingState);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _hostObserver.Attach(this);
        if (DataContext is not DaemonViewModel vm) return;
        // On-demand: re-check the OTD system-package state each time the Daemon tab is shown (fast, off the
        // UI thread), and start polling only while both this view and the host window are visible.
        if (vm.CheckOtdPackageCommand.CanExecute(null)) vm.CheckOtdPackageCommand.Execute(null);
        SyncPollingState(_hostObserver.IsActive);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _hostObserver.Detach();
        SyncPollingState(false);
        base.OnDetachedFromVisualTree(e);
    }

    private void SyncPollingState(bool active)
    {
        if (DataContext is not DaemonViewModel vm) return;
        if (active)
        {
            vm.Connection.StartTicking();
            vm.Process.StartPolling();
        }
        else
        {
            vm.Connection.StopTicking();
            vm.Process.StopPolling();
        }
    }
}
