using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Application;

/// <summary>
/// The promises of <see cref="IVirtualServerPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="VirtualServerContract"/> against the fake panel.
/// </summary>
public sealed class VirtualizorContractTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A repeated create creates one server and answers the same reference every time.
    /// </summary>
    [Fact]
    public async Task Create_Repeated_CreatesOnceAndKeepsTheReference()
    {
        var first = await VirtualServerContract.AssertCreateIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Create(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Panel.Count("addvs"));
        Assert.Single(Harness.Panel.Servers);
    }

    /// <summary>
    /// A repeated start starts once.
    /// </summary>
    [Fact]
    public async Task Start_Repeated_StartsOnce()
    {
        var server = Harness.Panel.AddServer("web01.example.com", running: false);

        await VirtualServerContract.AssertStartIsIdempotentAsync(Harness.Provider, ProviderHarness.On(server), 3, CancellationToken.None);

        Assert.Equal(1, Harness.Panel.CountAction("start"));
    }

    /// <summary>
    /// A repeated stop stops once.
    /// </summary>
    [Fact]
    public async Task Stop_Repeated_StopsOnce()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        await VirtualServerContract.AssertStopIsIdempotentAsync(Harness.Provider, ProviderHarness.On(server), 3, CancellationToken.None);

        Assert.Equal(1, Harness.Panel.CountAction("stop"));
    }

    /// <summary>
    /// A repeated suspend suspends once.
    /// </summary>
    [Fact]
    public async Task Suspend_Repeated_SuspendsOnce()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        await VirtualServerContract.AssertSuspendIsIdempotentAsync(
            Harness.Provider,
            new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "overdue"),
            3,
            CancellationToken.None);

        Assert.Equal(1, Harness.Panel.Count("vs", "suspend"));
    }

    /// <summary>
    /// A repeated unsuspend lifts the suspension once.
    /// </summary>
    [Fact]
    public async Task Unsuspend_Repeated_UnsuspendsOnce()
    {
        var server = Harness.Panel.AddServer("web01.example.com", running: false);
        server.Suspended = true;
        await Harness.MarkAsync(server, VirtualizorMark.Suspended);

        await VirtualServerContract.AssertUnsuspendIsIdempotentAsync(Harness.Provider, ProviderHarness.On(server), 3, CancellationToken.None);

        Assert.Equal(1, Harness.Panel.Count("vs", "unsuspend"));
    }

    /// <summary>
    /// A repeated terminate deletes once and then answers that the server is gone.
    /// </summary>
    [Fact]
    public async Task Terminate_Repeated_DeletesOnce()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        await VirtualServerContract.AssertTerminateIsIdempotentAsync(
            Harness.Provider,
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "cancelled"),
            3,
            CancellationToken.None);

        Assert.Equal(1, Harness.Panel.Count("vs", "delete"));
    }

    /// <summary>
    /// A repeated plan change is safe.
    /// </summary>
    [Fact]
    public async Task ChangePlan_Repeated_IsSafe()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        await VirtualServerContract.AssertChangePlanIsIdempotentAsync(
            Harness.Provider,
            new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, new PanelPackage("5")),
            3,
            CancellationToken.None);

        Assert.Equal(2048, server.Ram);
    }

    /// <summary>
    /// Every operation on a reference the panel does not hold answers not found, and a terminate already applied.
    /// </summary>
    [Fact]
    public async Task UnknownServer_IsNotFound()
    {
        await VirtualServerContract.AssertUnknownServerIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.OnUnknown(),
            new PanelPackage("5"),
            "1093",
            CancellationToken.None);
    }

    /// <summary>
    /// The catalogue lists every image and every plan once, each with an id and a name.
    /// </summary>
    [Fact]
    public async Task Catalog_IsWellFormed()
    {
        await VirtualServerContract.AssertCatalogIsWellFormedAsync(
            Harness.Provider,
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);
    }

    /// <summary>
    /// A suspended server is not started.
    /// </summary>
    [Fact]
    public async Task SuspendedServer_IsNotStarted()
    {
        var server = Harness.Panel.AddServer("web01.example.com", running: false);
        await Harness.MarkAsync(server, VirtualizorMark.Suspended);

        await VirtualServerContract.AssertSuspendedServerIsNotStartedAsync(Harness.Provider, ProviderHarness.On(server), CancellationToken.None);
    }

    /// <summary>
    /// Usage and the console answer values.
    /// </summary>
    [Fact]
    public async Task Reads_AnswerValues()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        await VirtualServerContract.AssertReadsAnswerValuesAsync(Harness.Provider, ProviderHarness.On(server), CancellationToken.None);
    }

    /// <summary>
    /// Following the cursors lists every server of the owner exactly once.
    /// </summary>
    [Fact]
    public async Task ListServers_IsComplete()
    {
        for (var index = 0; index < 120; index++)
        {
            Harness.Panel.AddServer($"web{index:D3}.example.com");
        }

        var accounts = await VirtualServerContract.AssertListServersIsCompleteAsync(Harness.Provider, ProviderHarness.Server(), 1000, CancellationToken.None);

        Assert.Equal(120, accounts.Count);
    }

    /// <summary>
    /// The connection test answers.
    /// </summary>
    [Fact]
    public async Task TestConnection_Answers()
    {
        await VirtualServerContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);
    }

    /// <summary>
    /// The contexts and answers that carry a secret print it masked.
    /// </summary>
    [Fact]
    public async Task Secrets_AreHidden()
    {
        var created = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        VirtualServerContract.AssertHidesSecrets(ProviderHarness.Server(), FakeVirtualizor.Key, FakeVirtualizor.Password);
        VirtualServerContract.AssertHidesSecrets(ProviderHarness.Create(), ProviderHarness.SamplePassword);
        VirtualServerContract.AssertHidesSecrets(created, ProviderHarness.SamplePassword);
    }
}
