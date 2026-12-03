using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Infrastructure;

/// <summary>
/// Which server records can be called, and that the endpoint never prints a credential.
/// </summary>
public sealed class VirtualizorEndpointTests
{
    /// <summary>
    /// A complete record over SSL gives the HTTPS address on port 4085 and the owner id.
    /// </summary>
    [Fact]
    public void TryCreate_WithACompleteRecord_GivesTheHttpsAddress()
    {
        var endpoint = VirtualizorEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.Equal(new Uri("https://panel.example.test:4085/"), endpoint.BaseAddress);
        Assert.Equal(3, endpoint.OwnerId);
    }

    /// <summary>
    /// A record that would send a credential in clear text, or that lacks one, or names no owner, gets no endpoint.
    /// </summary>
    [Fact]
    public void TryCreate_WithAnUnusableRecord_GivesNone()
    {
        Assert.Null(VirtualizorEndpoint.TryCreate(ProviderHarness.Server(useSsl: false)));
        Assert.Null(VirtualizorEndpoint.TryCreate(ProviderHarness.Server(key: "")));
        Assert.Null(VirtualizorEndpoint.TryCreate(ProviderHarness.Server(key: "two words")));
        Assert.Null(VirtualizorEndpoint.TryCreate(ProviderHarness.Server(password: null)));
        Assert.Null(VirtualizorEndpoint.TryCreate(ProviderHarness.Server(owner: "-3")));
        Assert.Null(VirtualizorEndpoint.TryCreate(ProviderHarness.Server(owner: "abc")));
        Assert.Null(VirtualizorEndpoint.TryCreate(
            new PanelServerConnection(7, "bad", "panel.example.test/evil", null, null, true, null, null, "k", "3", "p")));
        Assert.Null(VirtualizorEndpoint.TryCreate(ProviderHarness.Server(port: 70000)));
    }

    /// <summary>
    /// The address of a call starts with <c>act</c>, escapes every value and ends with the credentials.
    /// </summary>
    [Fact]
    public void Resolve_PutsTheCallFirstAndEscapesValues()
    {
        var endpoint = VirtualizorEndpoint.TryCreate(ProviderHarness.Server());
        Assert.NotNull(endpoint);

        var address = endpoint.Resolve([new("act", "vs"), new("x", "a&b=c")]);

        Assert.StartsWith("https://panel.example.test:4085/index.php?act=vs&x=a%26b%3Dc&adminapikey=", address.AbsoluteUri, StringComparison.Ordinal);
    }

    /// <summary>
    /// The text of the endpoint names neither the key nor the password.
    /// </summary>
    [Fact]
    public void ToString_HidesTheCredentials()
    {
        var text = VirtualizorEndpoint.TryCreate(ProviderHarness.Server())?.ToString() ?? string.Empty;

        Assert.DoesNotContain(FakeVirtualizor.Key, text, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeVirtualizor.Password, text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
    }
}
