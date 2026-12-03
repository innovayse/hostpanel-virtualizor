using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Application;

/// <summary>
/// Rebuild, terminate, plan change and the root password reset.
/// </summary>
public sealed class VirtualizorLifecycleTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A rebuild sends the template and the host's password twice (<c>newpass</c> and <c>conf</c>) in the form, and
    /// answers no generated password.
    /// </summary>
    [Fact]
    public async Task RebuildServer_SendsTheTemplateAndThePassword()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.RebuildServerAsync(ProviderHarness.Rebuild(server, "1092"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value!.GeneratedPassword);
        var rebuild = Assert.Single(Harness.Panel.Requests, request => request.Act == "rebuild");
        Assert.Equal("1", rebuild.Form["reos"]);
        Assert.Equal("1092", rebuild.Form["osid"]);
        Assert.Equal(ProviderHarness.SamplePassword, rebuild.Form["newpass"]);
        Assert.Equal(ProviderHarness.SamplePassword, rebuild.Form["conf"]);
        Assert.False(rebuild.Query.ContainsKey("newpass"));
        Assert.Equal(1092, server.OsId);
        Assert.False(await Harness.IsMarkedAsync(server, VirtualizorMark.Rebuilding));
    }

    /// <summary>
    /// A rebuild whose answer was lost is thrown and leaves its mark; the repeat finds the newer completed rebuild task
    /// and answers <c>AlreadyApplied</c> without erasing the disk again.
    /// </summary>
    [Fact]
    public async Task RebuildServer_RetriedAfterALostAnswer_DoesNotRebuildTwice()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        Harness.Panel.AddTask(server.Id, "rebuildvs", 2);
        Harness.Panel.DropRebuildAnswer = true;
        await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.RebuildServerAsync(ProviderHarness.Rebuild(server), CancellationToken.None));
        Assert.True(await Harness.IsMarkedAsync(server, VirtualizorMark.Rebuilding));
        Harness.Panel.DropRebuildAnswer = false;

        var retried = await Harness.Provider.RebuildServerAsync(ProviderHarness.Rebuild(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retried.Outcome);
        Assert.Equal(1, Harness.Panel.Count("rebuild"));
        Assert.False(await Harness.IsMarkedAsync(server, VirtualizorMark.Rebuilding));
    }

    /// <summary>
    /// A repeat that finds the earlier rebuild still running is thrown, so the host waits, and sends nothing.
    /// </summary>
    [Fact]
    public async Task RebuildServer_WhileTheEarlierRebuildRuns_ThrowsWithoutSending()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        await Harness.MarkAsync(server, VirtualizorMark.Rebuilding, "0");
        Harness.Panel.AddTask(server.Id, "rebuildvs", 1);

        var thrown = await Assert.ThrowsAsync<VirtualizorApiException>(
            () => Harness.Provider.RebuildServerAsync(ProviderHarness.Rebuild(server), CancellationToken.None));

        Assert.Equal(VirtualizorApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(0, Harness.Panel.Count("rebuild"));
    }

    /// <summary>
    /// A repeat that finds only rebuild tasks older than its mark knows the earlier call never reached the panel, and
    /// sends the rebuild now.
    /// </summary>
    [Fact]
    public async Task RebuildServer_WhenTheEarlierCallNeverArrived_SendsIt()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        var older = Harness.Panel.AddTask(server.Id, "rebuildvs", 2);
        await Harness.MarkAsync(server, VirtualizorMark.Rebuilding, older.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

        var result = await Harness.Provider.RebuildServerAsync(ProviderHarness.Rebuild(server), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, Harness.Panel.Count("rebuild"));
    }

    /// <summary>
    /// A rebuild of a suspended server is refused, and one with a template the panel does not list is refused.
    /// </summary>
    [Fact]
    public async Task RebuildServer_SuspendedOrUnknownImage_Refuses()
    {
        var suspended = Harness.Panel.AddServer("web01.example.com");
        await Harness.MarkAsync(suspended, VirtualizorMark.Suspended);
        var server = Harness.Panel.AddServer("web02.example.com");

        var denied = await Harness.Provider.RebuildServerAsync(ProviderHarness.Rebuild(suspended), CancellationToken.None);
        var unknown = await Harness.Provider.RebuildServerAsync(ProviderHarness.Rebuild(server, "4040"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, denied.Reason);
        Assert.Equal(PanelRefusalReason.ImageUnknown, unknown.Reason);
        Assert.Equal(0, Harness.Panel.Count("rebuild"));
    }

    /// <summary>
    /// A terminate deletes the server, waits until the panel no longer reports it and clears its marks.
    /// </summary>
    [Fact]
    public async Task TerminateServer_DeletesTheServer()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        await Harness.MarkAsync(server, VirtualizorMark.Suspended);

        var result = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Panel.Servers);
        Assert.Equal(1, Harness.Panel.Count("vs", "delete"));
        Assert.False(await Harness.IsMarkedAsync(server, VirtualizorMark.Suspended));
    }

    /// <summary>
    /// Deleting a server that is already gone is a success, and no delete is sent.
    /// </summary>
    [Fact]
    public async Task TerminateServer_WhenTheServerIsGone_IsAlreadyApplied()
    {
        var result = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.OnUnknown().Service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Panel.Count("vs", "delete"));
    }

    /// <summary>
    /// A server of another user is never deleted, whatever reference the host holds.
    /// </summary>
    [Fact]
    public async Task TerminateServer_OnAServerOfAnotherUser_DeletesNothing()
    {
        var foreign = Harness.Panel.AddServer("web01.example.com", owner: FakeVirtualizor.OtherUser);

        var result = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.On(foreign).Service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Single(Harness.Panel.Servers);
        Assert.Equal(0, Harness.Panel.Count("vs", "delete"));
    }

    /// <summary>
    /// A delete the panel accepted and still reports after the wait is answered <c>Pending</c>.
    /// </summary>
    [Fact]
    public async Task TerminateServer_WhenTheDeleteDoesNotShow_IsPending()
    {
        var server = Harness.Panel.AddServer("web01.example.com");
        Harness.Panel.KeepDeleted = true;

        var result = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
    }

    /// <summary>
    /// A plan change applies the memory, disk and cores of the plan with <c>act=editvs</c>, and nothing else.
    /// </summary>
    [Fact]
    public async Task ChangePlan_AppliesTheFiguresOfThePlan()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.ChangePlanAsync(
            new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, new PanelPackage("5")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var edit = Assert.Single(Harness.Panel.Requests, request => request.Act == "editvs");
        Assert.Equal(
            new[] { "cores", "editvps", "ram", "space", "vpsid" },
            edit.Form.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
        Assert.Equal(2048, server.Ram);
        Assert.Equal(50, server.Space);
        Assert.Equal(4, server.Cores);
        Assert.Equal(0, Harness.Panel.Count("managevps", "editvps"));
    }

    /// <summary>
    /// A plan the panel does not list is refused before anything changes.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ToAnUnknownPlan_RefusesThePackage()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.ChangePlanAsync(
            new PanelChangePackageContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, new PanelPackage("77")),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Panel.Count("editvs"));
    }

    /// <summary>
    /// The root password reset answers not supported for a known server and sends no edit, because the only documented
    /// call would reset unrelated settings of the server.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_IsNotSupported()
    {
        var server = Harness.Panel.AddServer("web01.example.com");

        var result = await Harness.Provider.ResetRootPasswordAsync(
            new PanelChangePasswordContext(ProviderHarness.Server(), ProviderHarness.On(server).Service, "New-pass-1234"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.DoesNotContain(Harness.Panel.Requests, request => request.Method == HttpMethod.Post);
    }
}
