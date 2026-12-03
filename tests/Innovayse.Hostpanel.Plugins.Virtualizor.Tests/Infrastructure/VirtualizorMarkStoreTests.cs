using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Storage;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Infrastructure;

/// <summary>
/// The marks in the host's plugin store: scoped by panel, and cleared with the server.
/// </summary>
public sealed class VirtualizorMarkStoreTests
{
    /// <summary>
    /// The same <c>vpsid</c> on two panels carries two separate marks.
    /// </summary>
    [Fact]
    public async Task Marks_OfTwoPanels_AreSeparate()
    {
        var store = new InMemoryPluginStore();
        var first = new VirtualizorMarkStore(store, 1);
        var second = new VirtualizorMarkStore(store, 2);

        await first.SetSuspendedAsync(101, true, CancellationToken.None);

        Assert.True(await first.IsSuspendedAsync(101, CancellationToken.None));
        Assert.False(await second.IsSuspendedAsync(101, CancellationToken.None));
    }

    /// <summary>
    /// A pending rebuild keeps its task id; a value the plugin did not write is no mark.
    /// </summary>
    [Fact]
    public async Task PendingRebuild_RoundTripsAndIgnoresForeignValues()
    {
        var store = new InMemoryPluginStore();
        var marks = new VirtualizorMarkStore(store, 1);

        await marks.SetPendingRebuildAsync(101, 600, CancellationToken.None);
        Assert.Equal(600, await marks.PendingRebuildAsync(101, CancellationToken.None));

        await store.SetAsync("server:1:vps:101:rebuilding", "-1", CancellationToken.None);
        Assert.Null(await marks.PendingRebuildAsync(101, CancellationToken.None));
    }

    /// <summary>
    /// Clearing a server removes every mark of it and nothing of another server.
    /// </summary>
    [Fact]
    public async Task ClearServer_RemovesOnlyThatServersMarks()
    {
        var marks = new VirtualizorMarkStore(new InMemoryPluginStore(), 1);
        await marks.SetSuspendedAsync(101, true, CancellationToken.None);
        await marks.SetPendingRebuildAsync(101, 5, CancellationToken.None);
        await marks.SetSuspendedAsync(102, true, CancellationToken.None);

        await marks.ClearServerAsync(101, CancellationToken.None);

        Assert.False(await marks.IsSuspendedAsync(101, CancellationToken.None));
        Assert.Null(await marks.PendingRebuildAsync(101, CancellationToken.None));
        Assert.True(await marks.IsSuspendedAsync(102, CancellationToken.None));
    }
}
