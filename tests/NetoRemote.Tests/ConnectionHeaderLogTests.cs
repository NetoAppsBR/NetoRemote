using NetoRemote.Core.Diagnostics;
using Xunit;

namespace NetoRemote.Tests;

public sealed class ConnectionHeaderLogTests
{
    [Fact]
    public void Record_CapsEntriesAtMaxSize()
    {
        var log = new ConnectionHeaderLog(maxEntries: 10);
        for (var i = 0; i < 25; i++)
        {
            log.Record(new ConnectionHeaderSnapshot(
                DateTimeOffset.UtcNow,
                "HTTP",
                47800,
                $"/p{i}",
                "127.0.0.1",
                "pc.tailnet.ts.net",
                "https://pc.tailnet.ts.net",
                "user@example.com",
                "User",
                "100.64.0.2",
                "https",
                "Safari"));
        }

        var items = log.GetRecent();
        Assert.Equal(10, items.Count);
        Assert.Equal("/p15", items[0].Path);
        Assert.Equal("/p24", items[^1].Path);
    }
}
