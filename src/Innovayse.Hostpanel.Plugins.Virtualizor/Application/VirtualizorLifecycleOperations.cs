using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Application;

/// <summary>
/// Create, terminate, rebuild and change plan. The root password reset is answered here as not supported, see
/// <see cref="ResetRootPasswordAsync"/>.
/// </summary>
internal sealed class VirtualizorLifecycleOperations
{
    /// <summary>
    /// Structured logger; it receives service ids and nothing the panel said, no hostname and no password.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public VirtualizorLifecycleOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Creates a server for a service, once. Virtualizor has no label or tag on a server, so the plugin keys the create
    /// on the hostname: it records the hostname of the service in the plugin store before it sends the create, and a
    /// repeat that finds a server of the owner with that hostname answers it as the earlier attempt. A server with the
    /// hostname that the service never recorded belongs to someone else and makes the name invalid.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="context">The create the host asked for.</param>
    /// <param name="defaultNodeId">The node of the plugin setting, used when the product names none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server, <c>AlreadyApplied</c> for a repeat, or a refusal.</returns>
    /// <exception cref="VirtualizorApiException">
    /// The outcome is unknown, or more than one server of the owner carries the hostname.
    /// </exception>
    public async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        VirtualServerCreateContext context,
        int defaultNodeId,
        CancellationToken ct)
    {
        if (!VirtualizorNames.IsValid(context.Name))
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.NameInvalid);
        }

        if (!VirtualizorIds.TryParse(context.Plan.Name, out var planId))
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.PackageUnknown);
        }

        if (!VirtualizorIds.TryParse(context.ImageId, out var osId))
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.ImageUnknown);
        }

        if (string.IsNullOrEmpty(context.RootPassword))
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.PasswordRejected);
        }

        if (!IsSingleLine(context.SshPublicKey) || VirtualizorProductOptions.TryRead(context.ProductOptions) is not { } options)
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.Other);
        }

        var earlier = await FindEarlierAsync(api, marks, context, ct);
        if (earlier is not null)
        {
            return earlier;
        }

        var plans = await api.ListPlansAsync(ct);
        if (plans.Failure is { } plansFailed)
        {
            return VirtualizorServerAccess.ValueFor<VirtualServerInstance>(plansFailed);
        }

        if (plans.Value.All(plan => plan.Id != planId))
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.PackageUnknown);
        }

        if (!await HasImageAsync(api, osId, ct))
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.ImageUnknown);
        }

        // Recorded before the call: if the answer is lost, the repeat recognises the server as its own.
        await marks.SetCreatedHostnameAsync(context.Service.ServiceId, context.Name, ct);
        var created = await api.CreateServerAsync(
            new VirtualizorNewServer(
                api.OwnerId,
                options.NodeId ?? defaultNodeId,
                planId,
                osId,
                context.Name,
                context.RootPassword,
                context.SshPublicKey,
                options.Ipv4Count),
            ct);
        if (created.Failure is not null)
        {
            return await AfterRefusedCreateAsync(api, marks, context, ct);
        }

        _logger.LogInformation("Virtualizor server created for service {ServiceId}.", context.Service.ServiceId);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            await DescribeAsync(api, created.Value.Id, ct));
    }

    /// <summary>
    /// Deletes a server for good. A server the panel no longer reports is already gone.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="service">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public async Task<PanelActionResult> TerminateAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, service, ct);
        if (loaded.Failure == VirtualizorFailure.NotFound)
        {
            if (VirtualizorIds.TryParse(service.ProvisioningRef, out var goneId))
            {
                await marks.ClearServerAsync(goneId, ct);
            }

            await marks.ClearCreatedHostnameAsync(service.ServiceId, ct);
            return PanelActionResult.AlreadyDone();
        }

        if (loaded.Failure is { } failed)
        {
            return VirtualizorServerAccess.ActionFor(failed);
        }

        var server = loaded.Value;
        var deleted = await api.DeleteAsync(server.Id, ct);
        if (deleted.Failure is { } notDeleted)
        {
            return VirtualizorServerAccess.ActionFor(notDeleted);
        }

        await marks.ClearServerAsync(server.Id, ct);
        await marks.ClearCreatedHostnameAsync(service.ServiceId, ct);
        _logger.LogInformation("Virtualizor server of service {ServiceId} deleted.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Reinstalls a server from an OS template with the root password the host chose. The disk is never erased twice:
    /// the newest rebuild task of the server is recorded before the call, and a repeat whose earlier answer was lost
    /// looks for a newer rebuild task instead of sending another one.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="context">The rebuild the host asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// No generated password, because the panel applies the one the host chose; <c>AlreadyApplied</c> when an earlier
    /// attempt finished; or a refusal.
    /// </returns>
    /// <exception cref="VirtualizorApiException">An earlier rebuild is still running, or the outcome is unknown.</exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        VirtualServerRebuildContext context,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ValueFor<VirtualServerRootPassword>(missing);
        }

        var server = loaded.Value;
        if (await marks.IsSuspendedAsync(server.Id, ct))
        {
            return VirtualizorServerAccess.Suspended<VirtualServerRootPassword>();
        }

        if (!VirtualizorIds.TryParse(context.ImageId, out var osId))
        {
            return Refused<VirtualServerRootPassword>(PanelRefusalReason.ImageUnknown);
        }

        if (string.IsNullOrEmpty(context.RootPassword))
        {
            return Refused<VirtualServerRootPassword>(PanelRefusalReason.PasswordRejected);
        }

        if (!IsSingleLine(context.SshPublicKey))
        {
            return Refused<VirtualServerRootPassword>(PanelRefusalReason.Other);
        }

        if (await marks.PendingRebuildAsync(server.Id, ct) is { } before)
        {
            var earlier = await api.RebuildTaskStateAsync(server.Id, before, ct);
            switch (earlier)
            {
                case VirtualizorTaskState.InProgress:
                    throw new VirtualizorApiException(
                        VirtualizorApiFailureKind.Unsettled,
                        "an earlier rebuild of the server is still running");
                case VirtualizorTaskState.Completed:
                    await marks.ClearPendingRebuildAsync(server.Id, ct);
                    return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.AlreadyDone(
                        new VirtualServerRootPassword(null));
                case VirtualizorTaskState.Errored:
                    await marks.ClearPendingRebuildAsync(server.Id, ct);
                    return Refused<VirtualServerRootPassword>(PanelRefusalReason.Other);
                default:
                    // No newer task: the earlier call never reached the panel, so sending it now erases nothing twice.
                    await marks.ClearPendingRebuildAsync(server.Id, ct);
                    break;
            }
        }

        if (!await HasImageAsync(api, osId, ct))
        {
            return Refused<VirtualServerRootPassword>(PanelRefusalReason.ImageUnknown);
        }

        await marks.SetPendingRebuildAsync(server.Id, await api.NewestRebuildTaskAsync(server.Id, ct), ct);
        var rebuilt = await api.RebuildAsync(server.Id, osId, context.RootPassword, context.SshPublicKey, ct);
        await marks.ClearPendingRebuildAsync(server.Id, ct);
        if (rebuilt.Failure is { } refused)
        {
            return VirtualizorServerAccess.ValueFor<VirtualServerRootPassword>(refused);
        }

        _logger.LogInformation("Virtualizor server of service {ServiceId} rebuild started.", context.Service.ServiceId);
        return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null));
    }

    /// <summary>
    /// Moves a server to the memory, disk and cores of another plan with <c>act=editvs</c>. The documented Admin API
    /// has no call that changes only the plan id of a server: <c>act=managevps</c> takes a plan, but it rebuilds
    /// several settings that are not sent (VNC, ACPI, the boot firmware) to their defaults, so the plugin does not use it.
    /// The panel keeps the old plan id on the server; its resources are the new plan's. Sending the same figures again
    /// changes nothing, so a repeat is safe.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="context">The plan change the host asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    public async Task<PanelActionResult> ChangePlanAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        PanelChangePackageContext context,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return VirtualizorServerAccess.ActionFor(missing);
        }

        var server = loaded.Value;
        if (await marks.IsSuspendedAsync(server.Id, ct))
        {
            return VirtualizorServerAccess.Suspended();
        }

        if (!VirtualizorIds.TryParse(context.Package.Name, out var planId))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var plans = await api.ListPlansAsync(ct);
        if (plans.Failure is { } plansFailed)
        {
            return VirtualizorServerAccess.ActionFor(plansFailed);
        }

        var plan = plans.Value.FirstOrDefault(candidate => candidate.Id == planId);
        if (plan is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        if (plan.RamMb is null && plan.SpaceGb is null && plan.Cores is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var applied = await api.ApplyPlanAsync(server.Id, plan, ct);
        if (applied.Failure is null)
        {
            _logger.LogInformation("Virtualizor server of service {ServiceId} moved to a plan.", context.Service.ServiceId);
        }

        return VirtualizorServerAccess.ActionFor(applied, PanelActionResult.Done());
    }

    /// <summary>
    /// Answers a root password reset. The only documented call that sets the root password of an existing server is
    /// <c>act=managevps</c> with <c>editvps=1</c>, and the documentation says that call rebuilds settings it is not sent
    /// (VNC, ACPI, APIC, the boot firmware) to their defaults. Sending it with a password alone could switch off the
    /// console or leave a UEFI server unbootable, so a known server answers not supported. The client sets a password
    /// with a rebuild.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="context">The reset the host asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for an unknown server, otherwise <c>NotSupported</c>.</returns>
    public static async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        IVirtualizorApi api,
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        var loaded = await VirtualizorServerAccess.LoadAsync(api, context.Service, ct);
        return loaded.Failure is { } missing
            ? VirtualizorServerAccess.ValueFor<VirtualServerRootPassword>(missing)
            : ValueResult<VirtualServerRootPassword, PanelRefusalReason>.NotSupported();
    }

    /// <summary>
    /// Builds a refusal of an operation that returns a value.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="reason">The reason.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<T, PanelRefusalReason> Refused<T>(PanelRefusalReason reason)
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Tells whether an SSH key is absent or on one line, as the panel requires.
    /// </summary>
    /// <param name="sshKey">The key, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the key can be sent.</returns>
    private static bool IsSingleLine(string? sshKey)
    {
        return sshKey is null || (sshKey.Length > 0 && !sshKey.Any(char.IsControl));
    }

    /// <summary>
    /// Tells whether the panel offers an OS template.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="osId">The <c>osid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the template is listed.</returns>
    /// <exception cref="VirtualizorApiException">The panel refused the listing, so the answer is unknown.</exception>
    private static async Task<bool> HasImageAsync(IVirtualizorApi api, int osId, CancellationToken ct)
    {
        var images = await api.ListImagesAsync(ct);
        if (images.Failure is not null)
        {
            throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                "the panel refused to list its OS templates");
        }

        var wanted = VirtualizorIds.Format(osId);
        return images.Value.Any(image => image.Id == wanted);
    }

    /// <summary>
    /// Reads the addresses of a new or found server for the answer of a create.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The instance with its addresses, or without them when the panel does not report the server yet. The generated
    /// password is always <see langword="null"/>, because the panel applies the one the host chose.
    /// </returns>
    private static async Task<VirtualServerInstance> DescribeAsync(IVirtualizorApi api, int id, CancellationToken ct)
    {
        var server = await api.GetServerAsync(id, ct);
        var reference = VirtualizorIds.Format(id);
        return server.Failure is null
            ? new VirtualServerInstance(reference, server.Value.IpAddress, server.Value.Ipv6Address, null)
            : new VirtualServerInstance(reference, null, null, null);
    }

    /// <summary>
    /// Looks for the server an earlier attempt of this create made.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="context">The create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the server when it is this service's, a <c>NameInvalid</c> refusal when the hostname
    /// is taken by another server of the owner, or <see langword="null"/> when no server carries the hostname.
    /// </returns>
    /// <exception cref="VirtualizorApiException">More than one server of the owner carries the hostname.</exception>
    private static async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>?> FindEarlierAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        VirtualServerCreateContext context,
        CancellationToken ct)
    {
        var found = await api.FindByHostnameAsync(context.Name, ct);
        if (found.Failure is { } failed)
        {
            return VirtualizorServerAccess.ValueFor<VirtualServerInstance>(failed);
        }

        if (found.Value.Count == 0)
        {
            return null;
        }

        if (found.Value.Count > 1)
        {
            throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                "more than one server of the owner carries the hostname of the create");
        }

        var recorded = await marks.CreatedHostnameAsync(context.Service.ServiceId, ct);
        if (!string.Equals(recorded, context.Name, StringComparison.OrdinalIgnoreCase))
        {
            return Refused<VirtualServerInstance>(PanelRefusalReason.NameInvalid);
        }

        return ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(
            await DescribeAsync(api, found.Value[0].Id, ct));
    }

    /// <summary>
    /// Decides the answer of a create the panel refused. The panel validates before it creates, but its answer does not
    /// say that nothing was made, so the plugin looks for the hostname once more before it reports the refusal.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="marks">The marks of the panel.</param>
    /// <param name="context">The create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server when it exists after all, otherwise a refusal with <c>Other</c>.</returns>
    /// <exception cref="VirtualizorApiException">
    /// The follow-up lookup was refused or found more than one server with the hostname, so it is unknown whether the
    /// create made a server. The recorded hostname is kept, so the retry recognises a server this attempt made instead
    /// of leaving it behind as someone else's.
    /// </exception>
    private async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> AfterRefusedCreateAsync(
        IVirtualizorApi api,
        IVirtualizorMarks marks,
        VirtualServerCreateContext context,
        CancellationToken ct)
    {
        var found = await api.FindByHostnameAsync(context.Name, ct);
        if (found.Failure is not null || found.Value.Count > 1)
        {
            throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                "the panel refused the create and it could not be confirmed that no server was made");
        }

        if (found.Value.Count == 1)
        {
            return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
                await DescribeAsync(api, found.Value[0].Id, ct));
        }

        await marks.ClearCreatedHostnameAsync(context.Service.ServiceId, ct);
        _logger.LogWarning("Virtualizor refused the create of service {ServiceId}.", context.Service.ServiceId);
        return Refused<VirtualServerInstance>(PanelRefusalReason.Other);
    }
}
