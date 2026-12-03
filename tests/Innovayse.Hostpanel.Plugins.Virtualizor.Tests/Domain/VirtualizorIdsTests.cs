using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Domain;

/// <summary>
/// The numeric ids the plugin exchanges with the host, the provisioning reference among them.
/// </summary>
public sealed class VirtualizorIdsTests
{
    /// <summary>
    /// Plain positive decimal ids are read.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The id.</param>
    [Theory]
    [InlineData("1", 1)]
    [InlineData("101", 101)]
    [InlineData("999999999", 999999999)]
    public void TryParse_PlainDigits_Reads(string text, int expected)
    {
        Assert.True(VirtualizorIds.TryParse(text, out var id));
        Assert.Equal(expected, id);
    }

    /// <summary>
    /// Anything else is refused, so a reference can never carry text into a query string.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("07")]
    [InlineData("-7")]
    [InlineData("+7")]
    [InlineData(" 7")]
    [InlineData("7&delete=8")]
    [InlineData("1234567890")]
    [InlineData("٣")]
    public void TryParse_AnythingElse_Refuses(string? text)
    {
        Assert.False(VirtualizorIds.TryParse(text, out _));
    }

    /// <summary>
    /// The master node, 0, is a valid node id but not a valid server id.
    /// </summary>
    [Fact]
    public void TryParseNonNegative_AcceptsZero()
    {
        Assert.True(VirtualizorIds.TryParseNonNegative("0", out var node));
        Assert.Equal(0, node);
        Assert.False(VirtualizorIds.TryParse("0", out _));
    }

    /// <summary>
    /// An id written and read again is the same id.
    /// </summary>
    [Fact]
    public void Format_RoundTrips()
    {
        Assert.True(VirtualizorIds.TryParse(VirtualizorIds.Format(4242), out var id));
        Assert.Equal(4242, id);
    }
}
