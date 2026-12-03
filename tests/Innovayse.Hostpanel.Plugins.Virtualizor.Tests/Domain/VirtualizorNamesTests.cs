using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Domain;

/// <summary>
/// The rule for a server name.
/// </summary>
public sealed class VirtualizorNamesTests
{
    /// <summary>
    /// Lower case host names, with dots, digits and inner hyphens, are accepted.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("web-0142")]
    [InlineData("a")]
    [InlineData("shop.example")]
    [InlineData("0-0")]
    public void IsValid_LowerCaseHostName_IsTrue(string name)
    {
        Assert.True(VirtualizorNames.IsValid(name));
    }

    /// <summary>
    /// Anything that is not a lower case host name is refused before a request is sent.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Web-0142")]
    [InlineData("-web")]
    [InlineData("web-")]
    [InlineData("web..one")]
    [InlineData("web_one")]
    [InlineData("web one")]
    [InlineData("web.")]
    public void IsValid_AnythingElse_IsFalse(string? name)
    {
        Assert.False(VirtualizorNames.IsValid(name));
    }

    /// <summary>
    /// The length limits of a label and of a whole name hold at their edges.
    /// </summary>
    [Fact]
    public void IsValid_LengthLimits_HoldAtTheirEdges()
    {
        var longestLabel = new string('a', VirtualizorNames.MaxLabelLength);
        var threeLabels = string.Join('.', longestLabel, longestLabel, longestLabel);
        var atTheLimit = threeLabels + "." + new string('a', VirtualizorNames.MaxLength - threeLabels.Length - 1);

        Assert.True(VirtualizorNames.IsValid(longestLabel));
        Assert.False(VirtualizorNames.IsValid(longestLabel + "a"));
        Assert.Equal(VirtualizorNames.MaxLength, atTheLimit.Length);
        Assert.True(VirtualizorNames.IsValid(atTheLimit));
        Assert.False(VirtualizorNames.IsValid(atTheLimit + "a"));
    }
}
