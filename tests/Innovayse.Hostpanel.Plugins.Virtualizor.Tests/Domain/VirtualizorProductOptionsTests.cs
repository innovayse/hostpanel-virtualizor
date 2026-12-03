using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Domain;

/// <summary>
/// The product options of a create.
/// </summary>
public sealed class VirtualizorProductOptionsTests
{
    /// <summary>
    /// No options mean no node and one IPv4 address.
    /// </summary>
    [Fact]
    public void TryRead_WithoutOptions_GivesTheDefaults()
    {
        Assert.Equal(new VirtualizorProductOptions(null, 1), VirtualizorProductOptions.TryRead(null));
        Assert.Equal(
            new VirtualizorProductOptions(null, 1),
            VirtualizorProductOptions.TryRead(new Dictionary<string, string> { ["other"] = "x" }));
    }

    /// <summary>
    /// The node and the IPv4 count are read when well formed.
    /// </summary>
    [Fact]
    public void TryRead_WithOptions_ReadsThem()
    {
        var options = VirtualizorProductOptions.TryRead(
            new Dictionary<string, string> { ["serverId"] = "0", ["ipv4"] = "16" });

        Assert.Equal(new VirtualizorProductOptions(0, 16), options);
    }

    /// <summary>
    /// A value that is not exactly accepted makes the whole set invalid.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("serverId", "-1")]
    [InlineData("serverId", "node2")]
    [InlineData("ipv4", "17")]
    [InlineData("ipv4", "")]
    public void TryRead_WithABadValue_IsInvalid(string key, string value)
    {
        Assert.Null(VirtualizorProductOptions.TryRead(new Dictionary<string, string> { [key] = value }));
    }
}
