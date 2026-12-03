using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Domain;

/// <summary>
/// The keys of the plugin store.
/// </summary>
public sealed class VirtualizorMarkKeysTests
{
    /// <summary>
    /// A key names the panel, the server and the mark, and keeps to the characters the store accepts.
    /// </summary>
    [Fact]
    public void For_NamesPanelServerAndMark()
    {
        Assert.Equal("server:7:vps:101:suspended", VirtualizorMarkKeys.For(7, 101, VirtualizorMark.Suspended));
        Assert.Equal("server:7:vps:101:rebuilding", VirtualizorMarkKeys.For(7, 101, VirtualizorMark.Rebuilding));
        Assert.Equal("server:7:service:42:create", VirtualizorMarkKeys.Create(7, 42));
        Assert.Matches("^[A-Za-z0-9.:_-]{1,200}$", VirtualizorMarkKeys.For(int.MaxValue, int.MaxValue, VirtualizorMark.Rebuilding));
    }

    /// <summary>
    /// A mark value this code does not handle is refused, never written under a guessed key.
    /// </summary>
    [Fact]
    public void For_AnUnknownMark_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => VirtualizorMarkKeys.For(7, 101, (VirtualizorMark)99));
    }
}
