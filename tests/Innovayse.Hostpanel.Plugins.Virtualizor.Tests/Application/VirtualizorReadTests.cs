using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Application;

/// <summary>
/// The catalogue, usage, the console, the server listing and the connection test.
/// </summary>
public sealed class VirtualizorReadTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Gets the catalogue context of the sample panel.
    /// </summary>
    private static VirtualServerCatalogContext Catalog => new(ProviderHarness.Server());

    /// <summary>
    /// The plans are named by their <c>plid</c> and carry their cores, memory and disk in bytes.
    /// </summary>
    [Fact]
    public async Task ListPlans_NamesPlansByIdWithTheirSizes()
    {
        var result = await Harness.Provider.ListPlansAsync(Catalog, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var plan = Assert.Single(result.Value!, candidate => candidate.Name == "5");
        Assert.Equal(4, plan.CpuCores);
        Assert.Equal(2048L * 1024 * 1024, plan.MemoryBytes);
        Assert.Equal(50L * 1024 * 1024 * 1024, plan.DiskBytes);
        Assert.Equal(2, result.Value!.Count);
    }

    /// <summary>
    /// The plans are read page by page until a short page, and every plan is listed once.
    /// </summary>
    [Fact]
    public async Task ListPlans_OverSeveralPages_ListsEveryPlanOnce()
    {
        Harness.Panel.Plans.Clear();
        for (var id = 1; id <= 120; id++)
        {
            Harness.Panel.Plans.Add((id, "plan-" + id, 512, 10, 1));
        }

        var result = await Harness.Provider.ListPlansAsync(Catalog, CancellationToken.None);

        Assert.Equal(120, result.Value!.Count);
        Assert.Equal(120, result.Value.Select(plan => plan.Name).Distinct().Count());
    }

    /// <summary>
    /// The images are the OS templates of the panel, named as the panel names them.
    /// </summary>
    [Fact]
    public async Task ListImages_ListsTheTemplates()
    {
        var result = await Harness.Provider.ListImagesAsync(Catalog, CancellationToken.None);

        Assert.Equal(
            new[] { ("1092", "almalinux-9.3-x86_64"), ("1093", "ubuntu-22.04-x86_64") },
            result.Value!.Select(image => (image.Id, image.Name)).OrderBy(pair => pair.Id, StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// Usage reports the power state, the memory and disk of the server and the traffic of the month with its
    /// allowance, in bytes.
    /// </summary>
    [Fact]
    public async Task GetServerUsage_ReportsStateSizesAndTraffic()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(server), CancellationToken.None);

        var usage = result.Value!;
        Assert.Equal(VirtualServerPowerState.Running, usage.State);
        Assert.Null(usage.CpuPercent);
        Assert.Equal(1024L * 1024 * 1024, usage.MemoryLimitBytes);
        Assert.Equal(20L * 1024 * 1024 * 1024, usage.DiskLimitBytes);
        Assert.Equal(24576L * 1024 * 1024, usage.BandwidthUsedBytes);
        Assert.Equal(512000L * 1024 * 1024, usage.BandwidthLimitBytes);
        Assert.Equal(ProviderHarness.Now, usage.ReadAt);
    }

    /// <summary>
    /// A server the plugin suspended is reported suspended, and an unlimited allowance is left out.
    /// </summary>
    [Fact]
    public async Task GetServerUsage_ForASuspendedServerWithoutALimit_ReportsSuspended()
    {
        var server = Harness.Panel.AddServer("web01.example.com", running: false);
        server.BandwidthLimitMb = 0;
        await Harness.MarkAsync(server, VirtualizorMark.Suspended);

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(VirtualServerPowerState.Suspended, result.Value!.State);
        Assert.Null(result.Value.BandwidthLimitBytes);
    }

    /// <summary>
    /// The console is the VNC endpoint the panel reports for the server: the endpoint form with no address and no expiry,
    /// well formed, whose printed form and the log hide the password.
    /// </summary>
    [Fact]
    public async Task CreateConsoleSession_AnswersTheVncEndpoint()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var console = result.Value!;
        VirtualServerContract.AssertConsoleIsWellFormed(console);
        Assert.Equal(string.Empty, console.Url);
        Assert.Null(console.ExpiresAt);
        var endpoint = Assert.IsType<VirtualServerConsoleEndpoint>(console.Endpoint);
        Assert.Equal(VirtualServerConsoleProtocol.Vnc, endpoint.Protocol);
        Assert.Equal(server.VncHost, endpoint.Host);
        Assert.Equal(server.VncPort, endpoint.Port);
        Assert.Equal(server.VncPassword, endpoint.Password);
        VirtualServerContract.AssertHidesSecrets(console, server.VncPassword);
        Assert.DoesNotContain(server.VncPassword, Harness.LoggedText(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The request is a GET of <c>act=vnc</c> with the <c>vpsid</c> as <c>novnc</c>, sent once, after the server was read.
    /// </summary>
    [Fact]
    public async Task CreateConsoleSession_AsksActVncForTheServer()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        await Harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(server), CancellationToken.None);

        var request = Assert.Single(Harness.Panel.Requests, candidate => candidate.Act == "vnc");
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(server.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), request.Query["novnc"]);
        Assert.Empty(request.Form);
    }

    /// <summary>
    /// A server the panel does not hold, or that belongs to another user, is not found, and no VNC detail is asked.
    /// </summary>
    [Fact]
    public async Task CreateConsoleSession_ForAnUnknownOrForeignServer_IsNotFound()
    {
        var foreign = Harness.Panel.AddServer("web02.example.com", owner: FakeVirtualizor.OtherUser);

        var unknown = await Harness.Provider.CreateConsoleSessionAsync(ProviderHarness.OnUnknown(), CancellationToken.None);
        var other = await Harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(foreign), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, other.Outcome);
        Assert.Equal(0, Harness.Panel.Count("vnc"));
    }

    /// <summary>
    /// A server the panel gives no VNC details for (VNC off) is not supported, and nothing is logged of the panel's text.
    /// </summary>
    [Fact]
    public async Task CreateConsoleSession_WhenVncIsOff_IsNotSupported()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        server.VncEnabled = false;

        var result = await Harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Equal(1, Harness.Panel.Count("vnc"));
    }

    /// <summary>
    /// An answer whose details have no host or a port outside 1 to 65535 is not supported rather than a broken console.
    /// </summary>
    [Theory]
    [InlineData("", 5910)]
    [InlineData("192.0.2.10", 0)]
    [InlineData("192.0.2.10", 70000)]
    public async Task CreateConsoleSession_WithUnusableDetails_IsNotSupported(string host, int port)
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        server.VncHost = host;
        server.VncPort = port;

        var result = await Harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
    }

    /// <summary>
    /// A panel that reports no password gives an endpoint without one.
    /// </summary>
    [Fact]
    public async Task CreateConsoleSession_WithoutAPassword_HasNone()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        server.VncPassword = string.Empty;

        var result = await Harness.Provider.CreateConsoleSessionAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value!.Endpoint!.Password);
    }

    /// <summary>
    /// The listing holds the servers of the owner only, with their hostname and address, and follows full pages.
    /// </summary>
    [Fact]
    public async Task ListServers_ListsTheOwnersServersAcrossPages()
    {
        for (var index = 0; index < 60; index++)
        {
            Harness.Panel.AddServer($"web{index:D2}.example.com", owner: index % 2 == 0 ? FakeVirtualizor.Owner : FakeVirtualizor.OtherUser);
        }

        var first = await Harness.Provider.ListServersAsync(new PanelListAccountsContext(ProviderHarness.Server(), null), CancellationToken.None);
        var second = await Harness.Provider.ListServersAsync(new PanelListAccountsContext(ProviderHarness.Server(), first.NextCursor), CancellationToken.None);

        Assert.Equal("2", first.NextCursor);
        Assert.Null(second.NextCursor);
        Assert.Equal(30, first.Accounts.Count + second.Accounts.Count);
        Assert.All(first.Accounts, account => Assert.NotNull(account.IpAddress));
        Assert.Equal("web00.example.com", first.Accounts[0].Domain);
    }

    /// <summary>
    /// The connection test answers connected for good credentials, refused credentials for wrong ones, and unreachable
    /// for a panel that cannot be reached, never throwing.
    /// </summary>
    [Fact]
    public async Task TestServerConnection_AnswersEveryOutcome()
    {
        var good = await Harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);
        var wrong = await Harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server(password: "Wrong-pass-1")), CancellationToken.None);
        Harness.Panel.Unreachable = true;
        var down = await Harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, good.Outcome);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, wrong.Outcome);
        Assert.Equal(PanelConnectionOutcome.Unreachable, down.Outcome);
    }

    /// <summary>
    /// A server record that cannot be called safely (no SSL, no key, no password, no owner id) is not configured, and
    /// nothing is sent.
    /// </summary>
    [Fact]
    public async Task TestServerConnection_WithAnUnusableRecord_IsNotConfiguredAndSendsNothing()
    {
        var records = new[]
        {
            ProviderHarness.Server(useSsl: false),
            ProviderHarness.Server(key: null),
            ProviderHarness.Server(password: " "),
            ProviderHarness.Server(owner: null),
            ProviderHarness.Server(owner: "0"),
        };

        foreach (var record in records)
        {
            var result = await Harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(record), CancellationToken.None);
            Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        }

        Assert.Empty(Harness.Panel.Requests);
    }
}
