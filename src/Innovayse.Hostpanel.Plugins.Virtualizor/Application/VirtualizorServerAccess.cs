using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Application;

/// <summary>
/// What every operation on an existing server shares: reading the server the host's reference names, refusing to touch
/// a server of another user, and turning a failure into an outcome.
/// </summary>
internal static class VirtualizorServerAccess
{
    /// <summary>
    /// Reads the server a service refers to.
    /// </summary>
    /// <param name="api">The client of the panel.</param>
    /// <param name="service">The service; its reference is the <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The server, or <c>NotFound</c> when the reference is not one the plugin issued, the panel does not report the
    /// server, or the server belongs to another user than the owner of the server record. A reference that names a
    /// server of someone else is treated as unknown, so the plugin never acts on it.
    /// </returns>
    public static async Task<VirtualizorResult<VirtualizorServer>> LoadAsync(
        IVirtualizorApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (!VirtualizorIds.TryParse(service.ProvisioningRef, out var id))
        {
            return VirtualizorResult<VirtualizorServer>.Fail(VirtualizorFailure.NotFound);
        }

        var loaded = await api.GetServerAsync(id, ct);
        if (loaded.Failure is null && loaded.Value.OwnerId != api.OwnerId)
        {
            return VirtualizorResult<VirtualizorServer>.Fail(VirtualizorFailure.NotFound);
        }

        return loaded;
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns no value.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c>, <c>Pending</c> for an unfinished change, otherwise a refusal.</returns>
    public static PanelActionResult ActionFor(VirtualizorFailure failure)
    {
        return failure switch
        {
            VirtualizorFailure.NotFound => PanelActionResult.NotFound(),
            VirtualizorFailure.Unfinished => PanelActionResult.Pending(),
            _ => PanelActionResult.Refused(VirtualizorErrors.ToRefusal(failure)),
        };
    }

    /// <summary>
    /// Turns the result of a call that returns no value into the answer of an operation.
    /// </summary>
    /// <param name="result">The result of the call.</param>
    /// <param name="onSuccess">The answer when the call succeeded.</param>
    /// <returns><paramref name="onSuccess"/>, or the answer for the failure.</returns>
    public static PanelActionResult ActionFor(VirtualizorResult result, PanelActionResult onSuccess)
    {
        return result.Failure is { } failure ? ActionFor(failure) : onSuccess;
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns a value.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c>, otherwise a refusal.</returns>
    public static ValueResult<T, PanelRefusalReason> ValueFor<T>(VirtualizorFailure failure)
        where T : class
    {
        return failure == VirtualizorFailure.NotFound
            ? ValueResult<T, PanelRefusalReason>.NotFound()
            : ValueResult<T, PanelRefusalReason>.Refused(VirtualizorErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Builds the refusal of an operation that returns no value for a server the host has suspended.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    public static PanelActionResult Suspended()
    {
        return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Builds the refusal of an operation that returns a value for a server the host has suspended.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    public static ValueResult<T, PanelRefusalReason> Suspended<T>()
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }
}
