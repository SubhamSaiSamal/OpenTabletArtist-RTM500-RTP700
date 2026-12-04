using System.IO;
using System;
using System.Threading;
using OpenTabletArtist.Services;
using Xunit;

namespace OpenTabletArtist.Tests;

public class SingleInstanceTests
{
    // Unique key per test so a real running app (or a parallel test) can't share our mutex/event.
    private static string Key() => "Test-" + Guid.NewGuid().ToString("N");

    [Fact]
    public void FirstInstance_IsPrimary()
    {
        using var first = new SingleInstance(Key());
        Assert.True(first.TryAcquire());
        Assert.True(first.IsPrimary);
    }

    [Fact]
    public void SecondInstance_IsNotPrimary_AndSignalsTheFirstToShow()
    {
        // Signalling is implemented on Windows (named event) and on Linux and macOS (Unix socket).
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return;

        var key = Key();
        using var first = new SingleInstance(key);
        Assert.True(first.TryAcquire());

        using var activated = new ManualResetEventSlim(false);
        first.ListenForActivation(() => activated.Set());

        using var second = new SingleInstance(key);
        Assert.False(second.TryAcquire()); // detects the primary
        Assert.False(second.IsPrimary);

        // The primary should have been woken to surface its window. A working signal arrives in
        // milliseconds; the generous timeout only bites on a genuine failure and absorbs ThreadPool
        // scheduling delay on loaded CI runners (the activation callback runs via
        // RegisterWaitForSingleObject), which previously flaked this test and blocked releases (#222).
        Assert.True(activated.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
        second.Dispose();
    }

    [Fact]
    public void AfterPrimaryDisposed_NextInstanceBecomesPrimary()
    {
        // The claim (Windows mutex, or a lock file on Linux and macOS) is released on Dispose.
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return;

        var key = Key();
        var first = new SingleInstance(key);
        Assert.True(first.TryAcquire());
        first.Dispose(); // primary exits, releasing the mutex

        using var next = new SingleInstance(key);
        Assert.True(next.TryAcquire()); // ownership is available again
        Assert.True(next.IsPrimary);
    }

    [Fact]
    public void UnixChannelPaths_KeepLinuxNames_AndFitTheMacSocketLimit()
    {
        // Linux keeps the names it has always used, so a new build still sees a running older one.
        var (linuxLock, linuxSocket) = SingleInstance.UnixChannelPaths(
            isMacOS: false, "/run/user/1000", "M.Mutex", "M.Show", key: "");
        Assert.Equal(Path.Combine("/run/user/1000", "M.Mutex.lock"), linuxLock);
        Assert.Equal(Path.Combine("/run/user/1000", "M.Show.sock"), linuxSocket);

        // macOS limits a socket path to 104 bytes and its temporary directory spends about half of that,
        // so the names are short and a long key is hashed instead of appended.
        const string macTemp = "/var/folders/ab/abcdefghijklmnopqrstuvwxyz012345/T/";
        var longKey = new string('k', 64);
        var (macLock, macSocket) = SingleInstance.UnixChannelPaths(
            isMacOS: true, macTemp, "OpenTabletArtist.SingleInstance.Mutex." + longKey,
            "OpenTabletArtist.SingleInstance.Show." + longKey, longKey);
        Assert.True(macSocket.Length < 104, $"{macSocket.Length} bytes: {macSocket}");
        Assert.NotEqual(macLock, macSocket);

        // Different keys must not share a channel, or two test runs would see each other.
        var (_, otherSocket) = SingleInstance.UnixChannelPaths(isMacOS: true, macTemp, "m", "e", "another-key");
        Assert.NotEqual(macSocket, otherSocket);
    }
}
