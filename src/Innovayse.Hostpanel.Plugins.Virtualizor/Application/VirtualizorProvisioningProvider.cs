using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Application;

/// <summary>
/// Virtualizor as a Hostpanel virtual server plugin (<see cref="IVirtualServerPlugin"/>, with the server listing of
/// <see cref="IVirtualServerListPlugin"/>), through the Admin API of a panel the operator runs. One instance serves every
/// panel: each call carries its server record, whose host name and port are the panel's address, whose API token is
/// the admin API key, whose password is the admin API password and whose account id is the <c>uid</c> of the
/// Virtualizor user that owns the servers the plugin creates. The plugin keeps no state between calls except the marks
/// in the host's plugin store. The provisioning reference of a server is its <c>vpsid</c>.
/// </summary>
/// <remarks>
/// Every request goes over HTTPS on the client the host's transport makes for the server record, so certificate
/// checks stay on, and only the operator can trust a self signed certificate for that one panel. The Admin API takes its
/// key and password in the query string of every request, which the documentation requires; the plugin never logs an
/// address and never puts one in an exception. An answer that is not a clear outcome (a server error, an answer that is
/// not the panel's JSON, a panel that cannot be reached) is thrown, so the host retries and never takes a service for
/// active. The console is the VNC endpoint of the server, and the root password reset answers not supported, see the operations.
/// </remarks>
public sealed class VirtualizorProvisioningProvider : ProvisioningProviderBase, IVirtualServerListPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "virtualizor";

    /// <summary>
    /// The host's transport, the only way the plugin reaches a panel.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The host's plugin-wide store, where the marks are kept.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// The clock the waits and the usage figures are measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Start, stop, restart, suspend and unsuspend.
    /// </summary>
    private readonly VirtualizorPowerOperations _power;

    /// <summary>
    /// Create, terminate, rebuild and plan change.
    /// </summary>
    private readonly VirtualizorLifecycleOperations _lifecycle;

    /// <summary>
    /// Usage.
    /// </summary>
    private readonly VirtualizorReadOperations _reads;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin; it holds no server data.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    /// <param name="store">The host's plugin-wide store, where the marks of the servers are kept.</param>
    public VirtualizorProvisioningProvider(
        IConfiguration configuration,
        ILogger<VirtualizorProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store)
        : this(configuration, logger, transport, store, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="store">The host's plugin-wide store.</param>
    /// <param name="time">The clock the waits and the usage figures are measured on.</param>
    internal VirtualizorProvisioningProvider(
        IConfiguration configuration,
        ILogger<VirtualizorProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _store = store;
        _time = time;
        _power = new VirtualizorPowerOperations(logger);
        _lifecycle = new VirtualizorLifecycleOperations(logger);
        _reads = new VirtualizorReadOperations(time);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateServerAsync(
        VirtualServerCreateContext context,
        CancellationToken ct)
    {
        if (ConfiguredNodeId() is not { } node)
        {
            return Task.FromResult(ValueResult<VirtualServerInstance, PanelRefusalReason>.Refused(PanelRefusalReason.Other));
        }

        return OnPanelAsync(
            context.Server,
            Denied<VirtualServerInstance>(),
            (api, marks) => _lifecycle.CreateAsync(api, marks, context, node, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StartServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            DeniedAction(),
            (api, marks) => _power.StartAsync(api, marks, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StopServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnPanelAsync(context.Server, DeniedAction(), (api, _) => _power.StopAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> RebootServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            DeniedAction(),
            (api, marks) => _power.RestartAsync(api, marks, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendServerAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            DeniedAction(),
            (api, marks) => _power.SuspendAsync(api, marks, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            DeniedAction(),
            (api, marks) => _power.UnsuspendAsync(api, marks, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> TerminateServerAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            DeniedAction(),
            (api, marks) => _lifecycle.TerminateAsync(api, marks, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildServerAsync(
        VirtualServerRebuildContext context,
        CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            Denied<VirtualServerRootPassword>(),
            (api, marks) => _lifecycle.RebuildAsync(api, marks, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePlanAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            DeniedAction(),
            (api, marks) => _lifecycle.ChangePlanAsync(api, marks, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            Denied<VirtualServerRootPassword>(),
            (api, _) => VirtualizorLifecycleOperations.ResetRootPasswordAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> CreateConsoleSessionAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            Denied<VirtualServerConsole>(),
            (api, _) => VirtualizorReadOperations.ConsoleAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> GetServerUsageAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            Denied<VirtualServerUsage>(),
            (api, marks) => _reads.UsageAsync(api, marks, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        VirtualServerCatalogContext context,
        CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerImage>>(),
            (api, _) => VirtualizorReadOperations.ListImagesAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        VirtualServerCatalogContext context,
        CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerPlan>>(),
            (api, _) => VirtualizorReadOperations.ListPlansAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestServerConnectionAsync(
        PanelTestConnectionContext context,
        CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            (api, _) => VirtualizorReadOperations.TestConnectionAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<PanelAccountListResult> ListServersAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return OnPanelAsync(
            context.Server,
            PanelAccountListResult.Refused(PanelRefusalReason.AccessDenied),
            (api, marks) => VirtualizorReadOperations.ListServersAsync(api, marks, context.Cursor, ct));
    }

    /// <summary>
    /// Builds the answer of an operation that returns no value when the saved server cannot be called.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static PanelActionResult DeniedAction()
    {
        return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Builds the answer of an operation that returns a value when the saved server cannot be called.
    /// </summary>
    /// <typeparam name="T">The kind of value the operation answers.</typeparam>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static ValueResult<T, PanelRefusalReason> Denied<T>()
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Reads the node setting.
    /// </summary>
    /// <returns>The node; 0 when the setting is empty, <see langword="null"/> when it is not a node id.</returns>
    private int? ConfiguredNodeId()
    {
        var text = GetConfig(VirtualizorConfigKeys.ServerId)?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        return VirtualizorIds.TryParseNonNegative(text, out var node) ? node : null;
    }

    /// <summary>
    /// Runs an operation against the panel a saved server points to.
    /// </summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">
    /// The answer when the record cannot be called: no SSL, no valid address, no key, no password or no owner id. Nothing
    /// is sent then.
    /// </param>
    /// <param name="run">The operation.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnPanelAsync<TResult>(
        PanelServerConnection server,
        TResult unusable,
        Func<IVirtualizorApi, IVirtualizorMarks, Task<TResult>> run)
    {
        var endpoint = VirtualizorEndpoint.TryCreate(server);
        if (endpoint is null)
        {
            return Task.FromResult(unusable);
        }

        var api = new VirtualizorApiClient(
            _transport.CreateClient(server),
            endpoint,
            _time,
            Logger,
            VirtualizorLimits.Default);
        return run(api, new VirtualizorMarkStore(_store, server.ServerId));
    }
}
