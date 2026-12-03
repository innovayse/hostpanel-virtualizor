using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Domain;

/// <summary>
/// The picking of the main addresses from the mixed list of the panel.
/// </summary>
public sealed class VirtualizorAddressesTests
{
    /// <summary>
    /// The first address of each family is taken, and text that is no address is skipped.
    /// </summary>
    [Fact]
    public void First_TakesTheFirstAddressOfEachFamily()
    {
        string[] addresses = ["not-an-address", "2001:db8::5", "203.0.113.10", "203.0.113.11"];

        Assert.Equal("203.0.113.10", VirtualizorAddresses.FirstIpv4(addresses));
        Assert.Equal("2001:db8::5", VirtualizorAddresses.FirstIpv6(addresses));
        Assert.Null(VirtualizorAddresses.FirstIpv6(["203.0.113.10"]));
    }
}
