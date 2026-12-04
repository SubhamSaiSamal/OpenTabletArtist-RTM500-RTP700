using System;
using OpenTabletArtist.Services;
using Xunit;

namespace OpenTabletArtist.Tests;

public class BackgroundOptimizationTests
{
    [Fact]
    public void ShouldPersistLastSeen_ThrottlesFrequentPollsToFiveMinutes()
    {
        var now = new DateTime(2026, 12, 5, 1, 30, 0, DateTimeKind.Local);

        Assert.True(AppSession.ShouldPersistLastSeen(null, now));
        Assert.True(AppSession.ShouldPersistLastSeen("", now));
        Assert.True(AppSession.ShouldPersistLastSeen("not-a-timestamp", now));

        var recent = now.AddSeconds(-30).ToString("o");
        Assert.False(AppSession.ShouldPersistLastSeen(recent, now));

        var fourMinutesAgo = now.AddMinutes(-4).ToString("o");
        Assert.False(AppSession.ShouldPersistLastSeen(fourMinutesAgo, now));

        var fiveMinutesAgo = now.AddMinutes(-5).ToString("o");
        Assert.True(AppSession.ShouldPersistLastSeen(fiveMinutesAgo, now));

        var futureSkew = now.AddMinutes(1).ToString("o");
        Assert.True(AppSession.ShouldPersistLastSeen(futureSkew, now));
    }
}
