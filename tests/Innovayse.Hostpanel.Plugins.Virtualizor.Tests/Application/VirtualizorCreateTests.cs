using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Application;

/// <summary>
/// Creating a server: what is sent, what is answered, and that a retry never creates a second paid server.
/// </summary>
public sealed class VirtualizorCreateTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A create sends the owner, the plan, the template, the hostname and the host's root password, and answers the
    /// reference and the addresses with no generated password, because the panel applies the one sent.
    /// </summary>
    [Fact]
    public async Task CreateServer_WithAKnownPlanAndImage_CreatesAndAnswersTheAddresses()
    {
        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var server = Assert.Single(Harness.Panel.Servers);
        Assert.Equal(ProviderHarness.Reference(server), result.Value!.ProvisioningRef);
        Assert.Equal(server.Ips[0], result.Value.IpAddress);
        Assert.Equal(server.Ips[1], result.Value.Ipv6Address);
        Assert.Null(result.Value.GeneratedPassword);
        Assert.False(result.Value.PasswordUnknown);
        var create = Assert.Single(Harness.Panel.Requests, request => request.Act == "addvs");
        Assert.Equal(HttpMethod.Post, create.Method);
        Assert.Equal("1", create.Form["addvps"]);
        Assert.Equal("3", create.Form["uid"]);
        Assert.Equal("0", create.Form["serid"]);
        Assert.Equal("5", create.Form["plid"]);
        Assert.Equal("1093", create.Form["osid"]);
        Assert.Equal("web01.example.com", create.Form["hostname"]);
        Assert.Equal(ProviderHarness.SamplePassword, create.Form["rootpass"]);
        Assert.Equal("1", create.Form["num_ips"]);
        Assert.False(create.Query.ContainsKey("rootpass"));
        Assert.Equal(ProviderHarness.SamplePassword, server.RootPassword);
    }

    /// <summary>
    /// The product options choose the node and the IPv4 count, and an SSH key is sent with the documented option.
    /// </summary>
    [Fact]
    public async Task CreateServer_WithOptionsAndAKey_SendsThem()
    {
        var options = new Dictionary<string, string> { ["serverId"] = "2", ["ipv4"] = "0" };

        await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: "ssh-ed25519 AAAAC3Nza sample@example.test", options: options),
            CancellationToken.None);

        var create = Assert.Single(Harness.Panel.Requests, request => request.Act == "addvs");
        Assert.Equal("2", create.Form["serid"]);
        Assert.Equal("0", create.Form["num_ips"]);
        Assert.Equal("add_ssh_keys", create.Form["ssh_options"]);
        Assert.Equal("ssh-ed25519 AAAAC3Nza sample@example.test", create.Form["sshkey"]);
    }

    /// <summary>
    /// The node setting is used when the product names no node.
    /// </summary>
    [Fact]
    public async Task CreateServer_WithTheNodeSetting_CreatesOnThatNode()
    {
        var harness = new ProviderHarness("4");

        await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal("4", Assert.Single(harness.Panel.Requests, request => request.Act == "addvs").Form["serid"]);
    }

    /// <summary>
    /// A create the panel refuses (over the user's limit, a full node) answers <c>Other</c>, creates nothing, forgets
    /// the recorded hostname and never carries the panel's text.
    /// </summary>
    [Fact]
    public async Task CreateServer_RefusedByThePanel_RefusesWithOtherAndCreatesNothing()
    {
        Harness.Panel.RefuseCreate = true;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Panel.Servers);
        Assert.Null(await Harness.Store.GetAsync("server:7:service:42:create", CancellationToken.None));
        Assert.DoesNotContain(FakeVirtualizor.RefusalText, Harness.LoggedText(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A refused create whose follow-up lookup is refused leaves the outcome unknown: it is thrown, so the service stays
    /// pending, and the recorded hostname is kept so the retry recognises a server the create may have made.
    /// </summary>
    [Fact]
    public async Task CreateServer_RefusedAndTheLookupRefused_ThrowsAndKeepsTheRecordedHostname()
    {
        Harness.Panel.RefuseCreate = true;
        Harness.Panel.RefuseListingAfterCreate = true;

        await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.NotNull(await Harness.Store.GetAsync("server:7:service:42:create", CancellationToken.None));
    }

    /// <summary>
    /// A create whose answer was lost is thrown, so the service stays pending; the repeat finds the server it made by
    /// the recorded hostname and answers <c>AlreadyApplied</c> with the same reference, without a second create.
    /// </summary>
    [Fact]
    public async Task CreateServer_RetriedAfterALostAnswer_DoesNotCreateTwice()
    {
        Harness.Panel.DropCreateAnswer = true;
        var lost = await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
        Assert.Equal(VirtualizorApiFailureKind.Unreachable, lost.Kind);
        Harness.Panel.DropCreateAnswer = false;

        var retried = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retried.Outcome);
        var server = Assert.Single(Harness.Panel.Servers);
        Assert.Equal(ProviderHarness.Reference(server), retried.Value!.ProvisioningRef);
        Assert.Null(retried.Value.GeneratedPassword);
        Assert.False(retried.Value.PasswordUnknown);
        Assert.Equal(1, Harness.Panel.Count("addvs"));
    }

    /// <summary>
    /// A server of the owner that already carries the hostname, and that this service never created, makes the name
    /// invalid; nothing is created.
    /// </summary>
    [Fact]
    public async Task CreateServer_WhenAnotherServerHasTheHostname_RefusesTheName()
    {
        Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Equal(0, Harness.Panel.Count("addvs"));
    }

    /// <summary>
    /// A server of another user with the same hostname is not the owner's and does not block the create.
    /// </summary>
    [Fact]
    public async Task CreateServer_WhenAnotherUserHasTheHostname_Creates()
    {
        Harness.Panel.AddServer("web01.example.com", owner: FakeVirtualizor.OtherUser);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, Harness.Panel.Servers.Count);
    }

    /// <summary>
    /// A plan or a template the panel does not list, or that is not an id, is refused before a create is sent.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="image">The image.</param>
    /// <param name="reason">The expected reason.</param>
    [Theory]
    [InlineData("77", "1093", PanelRefusalReason.PackageUnknown)]
    [InlineData("small", "1093", PanelRefusalReason.PackageUnknown)]
    [InlineData("5", "4040", PanelRefusalReason.ImageUnknown)]
    [InlineData("5", "ubuntu", PanelRefusalReason.ImageUnknown)]
    public async Task CreateServer_WithAnUnknownPlanOrImage_Refuses(string plan, string image, PanelRefusalReason reason)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: plan, image: image),
            CancellationToken.None);

        Assert.Equal(reason, result.Reason);
        Assert.Equal(0, Harness.Panel.Count("addvs"));
    }

    /// <summary>
    /// A name that is not a lower case host name, or a product option that is not accepted, is refused before anything
    /// is sent.
    /// </summary>
    [Fact]
    public async Task CreateServer_WithABadNameOrOption_RefusesWithoutARequest()
    {
        var badName = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(name: "Web 01"),
            CancellationToken.None);
        var badOption = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(options: new Dictionary<string, string> { ["ipv4"] = "many" }),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NameInvalid, badName.Reason);
        Assert.Equal(PanelRefusalReason.Other, badOption.Reason);
        Assert.Empty(Harness.Panel.Requests);
    }

    /// <summary>
    /// A panel that cannot be reached is thrown, never answered as a success, so the host keeps the service pending.
    /// </summary>
    [Fact]
    public async Task CreateServer_WhenThePanelCannotBeReached_Throws()
    {
        Harness.Panel.Unreachable = true;

        var thrown = await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(VirtualizorApiFailureKind.Unreachable, thrown.Kind);
        Assert.DoesNotContain(FakeVirtualizor.Password, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeVirtualizor.Key, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The root password reaches neither a log line nor the printed context.
    /// </summary>
    [Fact]
    public async Task CreateServer_NeverLogsTheRootPassword()
    {
        var context = ProviderHarness.Create();

        await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.DoesNotContain(ProviderHarness.SamplePassword, Harness.LoggedText(), StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.SamplePassword, context.ToString(), StringComparison.Ordinal);
    }
}
