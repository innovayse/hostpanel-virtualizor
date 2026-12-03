using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to the Admin API of one Virtualizor panel, as the owner user the server record names. A
/// method returns the value, <see cref="VirtualizorFailure.NotFound"/>, or <see cref="VirtualizorFailure.Refused"/>
/// when the panel answered with an <c>error</c>; an answer that leaves the outcome unknown (a server error, an answer
/// that is not the panel's JSON, an answer that is too large or too slow, a success without what it should carry, a
/// panel that cannot be reached or whose certificate is not trusted) is thrown as a
/// <see cref="Domain.Exceptions.VirtualizorApiException"/>. A power change or a delete returns after the panel shows it,
/// or after a bounded wait with <see cref="VirtualizorFailure.Unfinished"/>.
/// </summary>
public interface IVirtualizorApi
{
    /// <summary>
    /// Gets the <c>uid</c> of the user every server of this plugin belongs to, from the server record.
    /// </summary>
    int OwnerId { get; }

    /// <summary>
    /// Reads a virtual server.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server, or <c>NotFound</c> when the panel does not report it.</returns>
    Task<VirtualizorResult<VirtualizorServer>> GetServerAsync(int id, CancellationToken ct);

    /// <summary>
    /// Reads one page of the server listing of the whole panel.
    /// </summary>
    /// <param name="page">The page, from 1.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or <c>Refused</c>.</returns>
    Task<VirtualizorResult<VirtualizorPage<VirtualizorListedServer>>> ListServersAsync(int page, CancellationToken ct);

    /// <summary>
    /// Finds the servers of the owner whose hostname is the given one, reading every page of the listing.
    /// </summary>
    /// <param name="hostname">The hostname, compared without regard to case.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The servers; empty when there is none.</returns>
    Task<VirtualizorResult<IReadOnlyList<VirtualizorListedServer>>> FindByHostnameAsync(
        string hostname,
        CancellationToken ct);

    /// <summary>
    /// Lists every plan of the panel once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans.</returns>
    Task<VirtualizorResult<IReadOnlyList<VirtualizorPlan>>> ListPlansAsync(CancellationToken ct);

    /// <summary>
    /// Lists every OS template of the panel once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images; the id of an image is its <c>osid</c>.</returns>
    Task<VirtualizorResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct);

    /// <summary>
    /// Creates a virtual server.
    /// </summary>
    /// <param name="server">What to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The id of the new server, or <c>Refused</c>.</returns>
    Task<VirtualizorResult<VirtualizorCreatedServer>> CreateServerAsync(
        VirtualizorNewServer server,
        CancellationToken ct);

    /// <summary>
    /// Starts a server and waits until the panel reports it running.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, <c>Refused</c>, or <c>Unfinished</c>.</returns>
    Task<VirtualizorResult> StartAsync(VirtualizorServer server, CancellationToken ct);

    /// <summary>
    /// Stops a server (<c>action=stop</c>) and waits until the panel reports it stopped.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, <c>Refused</c>, or <c>Unfinished</c>.</returns>
    Task<VirtualizorResult> StopAsync(VirtualizorServer server, CancellationToken ct);

    /// <summary>
    /// Restarts a server. The panel reports no state that changes on a restart, so there is nothing to wait for.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Refused</c>.</returns>
    Task<VirtualizorResult> RestartAsync(VirtualizorServer server, CancellationToken ct);

    /// <summary>
    /// Suspends a server: the panel stops it and the end user cannot start it until it is unsuspended.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Refused</c>.</returns>
    Task<VirtualizorResult> SuspendAsync(int id, CancellationToken ct);

    /// <summary>
    /// Lifts a suspension. The server is not started.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Refused</c>.</returns>
    Task<VirtualizorResult> UnsuspendAsync(int id, CancellationToken ct);

    /// <summary>
    /// Deletes a server with its disks and waits until the panel no longer reports it.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, <c>Refused</c>, or <c>Unfinished</c>.</returns>
    Task<VirtualizorResult> DeleteAsync(int id, CancellationToken ct);

    /// <summary>
    /// Reinstalls a server from an OS template, erasing its disk, with the given root password. The panel does it as a
    /// background task.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="osId">The <c>osid</c>.</param>
    /// <param name="rootPassword">The new root password. Secret.</param>
    /// <param name="sshKey">An SSH public key to add, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success once the panel accepted the task, or <c>Refused</c>.</returns>
    Task<VirtualizorResult> RebuildAsync(int id, int osId, string rootPassword, string? sshKey, CancellationToken ct);

    /// <summary>
    /// Sets the memory, disk and cores of a server to those of a plan with <c>act=editvs</c>, which changes only the
    /// fields it is sent.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="plan">The plan whose figures to apply.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Refused</c>.</returns>
    Task<VirtualizorResult> ApplyPlanAsync(int id, VirtualizorPlan plan, CancellationToken ct);

    /// <summary>
    /// Reads the traffic of a server in the current month.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The traffic, or <c>NotFound</c> when the answer has no row for the server.</returns>
    Task<VirtualizorResult<VirtualizorBandwidth>> GetBandwidthAsync(int id, CancellationToken ct);

    /// <summary>
    /// Reads the VNC console details of a server with <c>act=vnc</c>.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The details, or <c>Refused</c> when the panel refused the call or answered without usable VNC details, as it does
    /// for a server whose virtualization has no VNC console.
    /// </returns>
    Task<VirtualizorResult<VirtualizorVnc>> GetVncAsync(int id, CancellationToken ct);

    /// <summary>
    /// Finds the id of the newest rebuild task of a server, whatever its state.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The task id, or 0 when the server has none.</returns>
    Task<long> NewestRebuildTaskAsync(int id, CancellationToken ct);

    /// <summary>
    /// Finds the state of a rebuild task of a server that is newer than a given task.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="afterTaskId">The newest task id seen before the rebuild was sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state, or <see langword="null"/> when there is no newer rebuild task.</returns>
    Task<VirtualizorTaskState?> RebuildTaskStateAsync(int id, long afterTaskId, CancellationToken ct);
}
