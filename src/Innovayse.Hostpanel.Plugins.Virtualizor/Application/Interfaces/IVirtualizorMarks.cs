namespace Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;

/// <summary>
/// What the plugin keeps about the servers of one panel in the host's plugin store: the suspensions it made, the
/// rebuild it sent and has not seen answered, and the hostname a service was created with. Only this plugin writes the
/// store. A store that cannot be reached throws, so the host retries.
/// </summary>
public interface IVirtualizorMarks
{
    /// <summary>
    /// Tells whether the plugin suspended a server.
    /// </summary>
    /// <param name="vpsId">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the suspended mark is set.</returns>
    Task<bool> IsSuspendedAsync(int vpsId, CancellationToken ct);

    /// <summary>
    /// Sets or clears the suspended mark. Setting a set mark and clearing a clear one change nothing.
    /// </summary>
    /// <param name="vpsId">The <c>vpsid</c>.</param>
    /// <param name="suspended"><see langword="true"/> to set the mark.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the new state.</returns>
    Task SetSuspendedAsync(int vpsId, bool suspended, CancellationToken ct);

    /// <summary>
    /// Reads the rebuild the plugin sent and has not seen answered.
    /// </summary>
    /// <param name="vpsId">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The newest rebuild task id before that rebuild, or <see langword="null"/> when none is pending.</returns>
    Task<long?> PendingRebuildAsync(int vpsId, CancellationToken ct);

    /// <summary>
    /// Records that a rebuild is about to be sent, with the newest rebuild task id seen before it.
    /// </summary>
    /// <param name="vpsId">The <c>vpsid</c>.</param>
    /// <param name="afterTaskId">The newest rebuild task id before the call, 0 when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the record.</returns>
    Task SetPendingRebuildAsync(int vpsId, long afterTaskId, CancellationToken ct);

    /// <summary>
    /// Forgets the pending rebuild of a server.
    /// </summary>
    /// <param name="vpsId">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds no such record.</returns>
    Task ClearPendingRebuildAsync(int vpsId, CancellationToken ct);

    /// <summary>
    /// Reads the hostname a service was created with.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The hostname, or <see langword="null"/> when the plugin never started a create for the service.</returns>
    Task<string?> CreatedHostnameAsync(int serviceId, CancellationToken ct);

    /// <summary>
    /// Records the hostname a service is created with, before the create is sent.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="hostname">The hostname.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the record.</returns>
    Task SetCreatedHostnameAsync(int serviceId, string hostname, CancellationToken ct);

    /// <summary>
    /// Forgets the hostname a service was created with.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds no such record.</returns>
    Task ClearCreatedHostnameAsync(int serviceId, CancellationToken ct);

    /// <summary>
    /// Clears every mark of a server that has been deleted.
    /// </summary>
    /// <param name="vpsId">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds no mark of the server.</returns>
    Task ClearServerAsync(int vpsId, CancellationToken ct);
}
