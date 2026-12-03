using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Application;

/// <summary>
/// Start, stop, restart, suspend and unsuspend. Every operation reads the server first, so a repeat that finds the state
/// it asks for answers <see cref="PanelOperationOutcome.AlreadyApplied"/> and sends nothing.
/// </summary>
internal sealed class VirtualizorPowerOperations
{
    /// <summary>
    /// Structured logger; it receives service ids and nothing the panel said.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public VirtualizorPowerOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Starts a server. A server the host suspended is refused.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public async Task<PanelActionResult> StartAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (await marks.IsSuspendedAsync(server.Id, ct))
        {
            return VirtualizorServerAccess.Suspended();
        }

        if (server.Power == VirtualizorPowerState.Running)
        {
            return PanelActionResult.AlreadyDone();
        }

        var started = await api.StartAsync(server, ct);
        if (started.Failure is null)
        {
            _logger.LogInformation("Virtualizor server of service {ServiceId} started.", service.ServiceId);
        }

        return VirtualizorServerAccess.ActionFor(started, PanelActionResult.Done());
    }

    /// <summary>
    /// Stops a server.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public async Task<PanelActionResult> StopAsync(IVirtualizorApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (server.Power == VirtualizorPowerState.Stopped)
        {
            return PanelActionResult.AlreadyDone();
        }

        var stopped = await api.StopAsync(server, ct);
        if (stopped.Failure is null)
        {
            _logger.LogInformation("Virtualizor server of service {ServiceId} stopped.", service.ServiceId);
        }

        return VirtualizorServerAccess.ActionFor(stopped, PanelActionResult.Done());
    }

    /// <summary>
    /// Restarts a running server. A suspended server is refused, a stopped one too, because a restart would start it.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public async Task<PanelActionResult> RestartAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (await marks.IsSuspendedAsync(server.Id, ct))
        {
            return VirtualizorServerAccess.Suspended();
        }

        if (server.Power == VirtualizorPowerState.Stopped)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var restarted = await api.RestartAsync(server, ct);
        if (restarted.Failure is null)
        {
            _logger.LogInformation("Virtualizor server of service {ServiceId} restarted.", service.ServiceId);
        }

        return VirtualizorServerAccess.ActionFor(restarted, PanelActionResult.Done());
    }

    /// <summary>
    /// Suspends a server with the panel's own suspension, which stops it and keeps the end user from starting it, and
    /// records the suspension. The panel is asked first and the mark is written after, so a mark never claims a
    /// suspension the panel did not make; a repeat that finds the mark sends nothing.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public async Task<PanelActionResult> SuspendAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (await marks.IsSuspendedAsync(server.Id, ct))
        {
            return PanelActionResult.AlreadyDone();
        }

        var suspended = await api.SuspendAsync(server.Id, ct);
        if (suspended.Failure is { } refused)
        {
            return VirtualizorServerAccess.ActionFor(refused);
        }

        await marks.SetSuspendedAsync(server.Id, true, ct);
        _logger.LogInformation("Virtualizor server of service {ServiceId} suspended.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Lifts a suspension the plugin made. The server is not started. A server without the mark is left alone, so the
    /// plugin never lifts a suspension an administrator made in the panel.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public async Task<PanelActionResult> UnsuspendAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (!await marks.IsSuspendedAsync(server.Id, ct))
        {
            return PanelActionResult.AlreadyDone();
        }

        var unsuspended = await api.UnsuspendAsync(server.Id, ct);
        if (unsuspended.Failure is { } refused)
        {
            return VirtualizorServerAccess.ActionFor(refused);
        }

        await marks.SetSuspendedAsync(server.Id, false, ct);
        _logger.LogInformation("Virtualizor server of service {ServiceId} unsuspended.", service.ServiceId);
        return PanelActionResult.Done();
    }
}
