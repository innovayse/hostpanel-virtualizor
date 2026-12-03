using System.Globalization;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Storage;

/// <summary>
/// Keeps the marks of the servers of one panel in the host's plugin store, under the keys
/// <see cref="VirtualizorMarkKeys"/> names. A value that is not what the plugin wrote is treated as no mark, never as a
/// guess.
/// </summary>
internal sealed class VirtualizorMarkStore : IVirtualizorMarks
{
    /// <summary>
    /// The plugin-wide store the host provides, scoped to this plugin alone.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// The host's id of the server record of the panel, which scopes every key.
    /// </summary>
    private readonly int _panelId;

    /// <summary>
    /// Initializes the store of marks of one panel.
    /// </summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    /// <param name="panelId">The host's id of the server record of the panel.</param>
    public VirtualizorMarkStore(IPluginStore store, int panelId)
    {
        _store = store;
        _panelId = panelId;
    }

    /// <inheritdoc/>
    public async Task<bool> IsSuspendedAsync(int vpsId, CancellationToken ct)
    {
        return await _store.GetAsync(Key(vpsId, VirtualizorMark.Suspended), ct) is not null;
    }

    /// <inheritdoc/>
    public async Task SetSuspendedAsync(int vpsId, bool suspended, CancellationToken ct)
    {
        var key = Key(vpsId, VirtualizorMark.Suspended);
        if (suspended)
        {
            await _store.SetAsync(key, VirtualizorMarkKeys.SetValue, ct);
        }
        else
        {
            _ = await _store.RemoveAsync(key, ct);
        }
    }

    /// <inheritdoc/>
    public async Task<long?> PendingRebuildAsync(int vpsId, CancellationToken ct)
    {
        var text = await _store.GetAsync(Key(vpsId, VirtualizorMark.Rebuilding), ct);
        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var taskId) ? taskId : null;
    }

    /// <inheritdoc/>
    public Task SetPendingRebuildAsync(int vpsId, long afterTaskId, CancellationToken ct)
    {
        return _store.SetAsync(
            Key(vpsId, VirtualizorMark.Rebuilding),
            afterTaskId.ToString(CultureInfo.InvariantCulture),
            ct);
    }

    /// <inheritdoc/>
    public async Task ClearPendingRebuildAsync(int vpsId, CancellationToken ct)
    {
        _ = await _store.RemoveAsync(Key(vpsId, VirtualizorMark.Rebuilding), ct);
    }

    /// <inheritdoc/>
    public Task<string?> CreatedHostnameAsync(int serviceId, CancellationToken ct)
    {
        return _store.GetAsync(VirtualizorMarkKeys.Create(_panelId, serviceId), ct);
    }

    /// <inheritdoc/>
    public Task SetCreatedHostnameAsync(int serviceId, string hostname, CancellationToken ct)
    {
        return _store.SetAsync(VirtualizorMarkKeys.Create(_panelId, serviceId), hostname, ct);
    }

    /// <inheritdoc/>
    public async Task ClearCreatedHostnameAsync(int serviceId, CancellationToken ct)
    {
        _ = await _store.RemoveAsync(VirtualizorMarkKeys.Create(_panelId, serviceId), ct);
    }

    /// <inheritdoc/>
    public async Task ClearServerAsync(int vpsId, CancellationToken ct)
    {
        foreach (var mark in Enum.GetValues<VirtualizorMark>())
        {
            _ = await _store.RemoveAsync(Key(vpsId, mark), ct);
        }
    }

    /// <summary>
    /// Builds the key of one mark of one server of this panel.
    /// </summary>
    /// <param name="vpsId">The <c>vpsid</c>.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>The key.</returns>
    private string Key(int vpsId, VirtualizorMark mark)
    {
        return VirtualizorMarkKeys.For(_panelId, vpsId, mark);
    }
}
