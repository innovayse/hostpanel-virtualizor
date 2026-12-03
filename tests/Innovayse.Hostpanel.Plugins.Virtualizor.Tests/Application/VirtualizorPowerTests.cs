using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Application;

/// <summary>
/// Start, stop, restart, suspend and unsuspend: what is sent, and that a repeat is safe.
/// </summary>
public sealed class VirtualizorPowerTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A stopped server is started with <c>action=start</c> on its node, and the answer waits for it to run.
    /// </summary>
    [Fact]
    public async Task StartServer_WhenStopped_StartsIt()
    {
        var server = Harness.Panel.AddServer("web01.example.com", running: false);
        server.NodeId = 2;

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(server.Running);
        var start = Assert.Single(Harness.Panel.Requests, request => request.Query.GetValueOrDefault("action") == "start");
        Assert.Equal("2", start.Query["serid"]);
        Assert.Equal(ProviderHarness.Reference(server), start.Query["vpsid"]);
    }

    /// <summary>
    /// A running server is already started and nothing is sent.
    /// </summary>
    [Fact]
    public async Task StartServer_WhenRunning_IsAlreadyApplied()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Panel.CountAction("start"));
    }

    /// <summary>
    /// A running server is stopped with <c>action=stop</c>; a repeat is already applied.
    /// </summary>
    [Fact]
    public async Task StopServer_Repeated_StopsOnce()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var first = await Harness.Provider.StopServerAsync(ProviderHarness.On(server), CancellationToken.None);
        var second = await Harness.Provider.StopServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(1, Harness.Panel.CountAction("stop"));
        Assert.False(server.Running);
    }

    /// <summary>
    /// A stop the panel accepted and does not show within the wait is answered <c>Pending</c>, so the host repeats it.
    /// </summary>
    [Fact]
    public async Task StopServer_WhenTheChangeDoesNotShow_IsPending()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        Harness.Panel.IgnorePowerChanges = true;

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.True(Harness.Clock.Elapsed <= TimeSpan.FromSeconds(90));
        Assert.True(Harness.Clock.Pauses > 0);
    }

    /// <summary>
    /// A running server is restarted with <c>action=restart</c>; a stopped one is refused, because a restart would start
    /// it.
    /// </summary>
    [Fact]
    public async Task RebootServer_RestartsARunningServerAndRefusesAStoppedOne()
    {
        var running = Harness.Panel.AddServer("web01.example.com");
        var stopped = Harness.Panel.AddServer("web02.example.com", running: false);

        var restarted = await Harness.Provider.RebootServerAsync(ProviderHarness.On(running), CancellationToken.None);
        var refused = await Harness.Provider.RebootServerAsync(ProviderHarness.On(stopped), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, restarted.Outcome);
        Assert.Equal(PanelRefusalReason.Other, refused.Reason);
        Assert.Equal(1, Harness.Panel.CountAction("restart"));
    }

    /// <summary>
    /// A suspend uses the panel's own suspension and records it; a repeat sends nothing, and start and restart are then
    /// refused with <c>AccessDenied</c>.
    /// </summary>
    [Fact]
    public async Task SuspendServer_SuspendsOnceAndBlocksStart()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        var context = new PanelSuspendContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "overdue");

        var first = await Harness.Provider.SuspendServerAsync(context, CancellationToken.None);
        var second = await Harness.Provider.SuspendServerAsync(context, CancellationToken.None);
        var start = await Harness.Provider.StartServerAsync(ProviderHarness.On(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(1, Harness.Panel.Count("vs", "suspend"));
        Assert.True(server.Suspended);
        Assert.True(await Harness.IsMarkedAsync(server, VirtualizorMark.Suspended));
        Assert.Equal(PanelRefusalReason.AccessDenied, start.Reason);
    }

    /// <summary>
    /// An unsuspend lifts the suspension the plugin made and clears the mark; the server stays stopped. A server the
    /// plugin did not suspend is left alone.
    /// </summary>
    [Fact]
    public async Task UnsuspendServer_LiftsOnlyTheSuspensionThePluginMade()
    {
        var server = Harness.Panel.AddServer("web01.example.com", running: false);
        server.Suspended = true;
        await Harness.MarkAsync(server, VirtualizorMark.Suspended);
        var other = Harness.Panel.AddServer("web02.example.com", running: false);
        other.Suspended = true;

        var lifted = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(server), CancellationToken.None);
        var untouched = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(other), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, lifted.Outcome);
        Assert.False(server.Suspended);
        Assert.False(server.Running);
        Assert.False(await Harness.IsMarkedAsync(server, VirtualizorMark.Suspended));
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, untouched.Outcome);
        Assert.True(other.Suspended);
    }

    /// <summary>
    /// A server of another user is unknown to the plugin: nothing is sent to it.
    /// </summary>
    [Fact]
    public async Task StopServer_OnAServerOfAnotherUser_IsNotFound()
    {
        var foreign = Harness.Panel.AddServer("web01.example.com", owner: FakeVirtualizor.OtherUser);

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(foreign), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, Harness.Panel.CountAction("stop"));
        Assert.True(foreign.Running);
    }
}
