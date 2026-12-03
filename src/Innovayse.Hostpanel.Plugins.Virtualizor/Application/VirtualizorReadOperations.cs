using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Application;

/// <summary>
/// Usage, console, the catalogue, the server listing and the connection test.
/// </summary>
internal sealed class VirtualizorReadOperations
{
    /// <summary>
    /// The clock the usage figures are stamped with.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="time">The clock the usage figures are stamped with.</param>
    public VirtualizorReadOperations(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>
    /// Reports the usage of a server: its power state (suspended when the plugin suspended it), the memory and disk it
    /// has, and the traffic of the month with its allowance. The documented Admin API reports processor, memory and disk
    /// use only per node (<c>act=vps_stats</c>), so those figures are left out. A failed traffic read leaves the traffic
    /// out and keeps the rest.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The usage, or <c>NotFound</c>.</returns>
    public async Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> UsageAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ValueFor<VirtualServerUsage>(missing);
        }

        var server = loaded.Value;
        var state = await marks.IsSuspendedAsync(server.Id, ct)
            ? VirtualServerPowerState.Suspended
            : server.Power == VirtualizorPowerState.Running
                ? VirtualServerPowerState.Running
                : VirtualServerPowerState.Stopped;
        var bandwidth = await ReadBandwidthAsync(api, server.Id, ct);
        return ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(
                state,
                null,
                null,
                VirtualizorSizes.FromMegabytes(server.RamMb),
                null,
                VirtualizorSizes.FromGigabytes(server.DiskGb),
                VirtualizorSizes.FromMegabytes(bandwidth?.UsedMb),
                bandwidth is { LimitMb: > 0 } limited ? VirtualizorSizes.FromMegabytes(limited.LimitMb) : null,
                _time.GetUtcNow()));
    }

    /// <summary>
    /// Answers a console request with the VNC endpoint of the server. The documented <c>act=vnc</c> answers a VNC host,
    /// port and password for a VNC client, not an address a browser can open, so the console is the endpoint form
    /// (<see cref="VirtualServerConsole.FromEndpoint"/>) with no address and no expiry, as the panel states none. The
    /// password is a secret: it is neither logged nor put into an address. A panel that refuses the call or answers
    /// without VNC details (VNC is off, or the virtualization has no VNC console) is not supported.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for an unknown server, otherwise <c>NotSupported</c>.</returns>
    public static async Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> ConsoleAsync(
        IVirtualizorApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ValueFor<VirtualServerConsole>(missing);
        }

        var vnc = await api.GetVncAsync(loaded.Value.Id, ct);
        if (vnc.Failure is not null)
        {
            return ValueResult<VirtualServerConsole, PanelRefusalReason>.NotSupported();
        }

        var endpoint = new VirtualServerConsoleEndpoint(
            VirtualServerConsoleProtocol.Vnc,
            vnc.Value.Host,
            vnc.Value.Port,
            vnc.Value.Password);
        return ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            VirtualServerConsole.FromEndpoint(endpoint, null));
    }

    /// <summary>
    /// Lists the OS templates of the panel.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images.</returns>
    public static async Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        IVirtualizorApi api,
        CancellationToken ct)
    {
        var images = await api.ListImagesAsync(ct);
        return images.Failure is { } failed
            ? VirtualizorServerAccess.ValueFor<IReadOnlyList<VirtualServerImage>>(failed)
            : ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Done(images.Value);
    }

    /// <summary>
    /// Lists the plans of the panel. The name of a plan is its <c>plid</c>, which is what a product stores and a create
    /// sends; the panel does not keep plan names unique.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans.</returns>
    public static async Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        IVirtualizorApi api,
        CancellationToken ct)
    {
        var plans = await api.ListPlansAsync(ct);
        if (plans.Failure is { } failed)
        {
            return VirtualizorServerAccess.ValueFor<IReadOnlyList<VirtualServerPlan>>(failed);
        }

        IReadOnlyList<VirtualServerPlan> listed = plans.Value
            .Select(plan => new VirtualServerPlan(
                VirtualizorIds.Format(plan.Id),
                plan.Cores,
                VirtualizorSizes.FromMegabytes(plan.RamMb),
                VirtualizorSizes.FromGigabytes(plan.SpaceGb)))
            .ToList();
        return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done(listed);
    }

    /// <summary>
    /// Lists one page of the servers of the owner. The cursor is the page number of the panel's listing; a page can hold
    /// no server of the owner and still have a next one.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="cursor">The cursor, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or a refusal for a cursor the plugin did not hand out.</returns>
    public static async Task<PanelAccountListResult> ListServersAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        string? cursor,
        CancellationToken ct)
    {
        var page = 1;
        if (cursor is not null && !VirtualizorIds.TryParse(cursor, out page))
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var listed = await api.ListServersAsync(page, ct);
        if (listed.Failure is { } failed)
        {
            return PanelAccountListResult.Refused(VirtualizorErrors.ToRefusal(failed));
        }

        var accounts = new List<PanelAccount>();
        foreach (var server in listed.Value.Items.Where(server => server.OwnerId == api.OwnerId))
        {
            var status = await marks.IsSuspendedAsync(server.Id, ct)
                ? PanelAccountStatus.Suspended
                : PanelAccountStatus.Active;
            accounts.Add(
                new PanelAccount(VirtualizorIds.Format(server.Id), server.Hostname, status, null, null)
                {
                    IpAddress = server.IpAddress,
                });
        }

        var next = listed.Value.HasMore ? VirtualizorIds.Format(page + 1) : null;
        return PanelAccountListResult.Page(accounts, next);
    }

    /// <summary>
    /// Tests the connection with the first page of the server listing. The panel answers wrong credentials with an
    /// <c>error</c> member, which is taken as refused credentials, the only refusal a plain listing can meet.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome; never thrown for a panel that cannot be reached.</returns>
    public static async Task<PanelConnectionTestResult> TestConnectionAsync(IVirtualizorApi api, CancellationToken ct)
    {
        try
        {
            var listed = await api.ListServersAsync(1, ct);
            return listed.Failure is null
                ? PanelConnectionTestResult.Connected(null, null)
                : PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (VirtualizorApiException)
        {
            // Every transport fault, TLS failure, deadline and unusable answer is a VirtualizorApiException.
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>
    /// Reads the traffic of a server, leaving it out when the read fails.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The traffic, or <see langword="null"/>.</returns>
    private static async Task<VirtualizorBandwidth?> ReadBandwidthAsync(IVirtualizorApi api, int id, CancellationToken ct)
    {
        try
        {
            var bandwidth = await api.GetBandwidthAsync(id, ct);
            return bandwidth.Failure is null ? bandwidth.Value : null;
        }
        catch (VirtualizorApiException)
        {
            // The rest of the usage is still worth answering; the traffic figure is simply absent.
            return null;
        }
    }
}
