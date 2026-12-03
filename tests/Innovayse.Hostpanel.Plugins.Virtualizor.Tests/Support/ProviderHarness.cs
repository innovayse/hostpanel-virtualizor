using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake panel behind a
/// fake transport, a recording logger, an in memory plugin store and a clock whose pauses take no time. It is the one
/// place a provider is built in the tests, and it also builds the contexts the tests send.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The root password every sample create and rebuild asks for; synthetic.
    /// </summary>
    public const string SamplePassword = "Sample-root-pass-9154";

    /// <summary>
    /// The host name of the saved panel; a reserved test name, answered by the fake.
    /// </summary>
    public const string Host = "panel.example.test";

    /// <summary>
    /// The host's id of the server record of the panel.
    /// </summary>
    public const int PanelId = 7;

    /// <summary>
    /// The host's id of the sample service.
    /// </summary>
    public const int ServiceId = 42;

    /// <summary>
    /// The moment the clock starts at.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness with an empty panel and no node setting.
    /// </summary>
    /// <param name="serverIdSetting">The value of the node setting, or <see langword="null"/> to leave it out.</param>
    public ProviderHarness(string? serverIdSetting = null)
    {
        Panel = new FakeVirtualizor();
        Transport = new FakePanelTransport(Panel);
        Log = new RecordingLogger<VirtualizorProvisioningProvider>();
        Clock = new SteppingClock(Now);
        Store = new InMemoryPluginStore();
        var settings = new Dictionary<string, string?>();
        if (serverIdSetting is not null)
        {
            settings["integration:virtualizor:serverId"] = serverIdSetting;
        }

        Provider = new VirtualizorProvisioningProvider(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Log,
            Transport,
            Store,
            Clock);
    }

    /// <summary>
    /// Gets the fake panel.
    /// </summary>
    public FakeVirtualizor Panel { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<VirtualizorProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the plugin store the provider keeps its marks in.
    /// </summary>
    public InMemoryPluginStore Store { get; }

    /// <summary>
    /// Gets the clock.
    /// </summary>
    public SteppingClock Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public VirtualizorProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the saved panel, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="key">The admin API key.</param>
    /// <param name="password">The admin API password.</param>
    /// <param name="owner">The account id, the owner's <c>uid</c>.</param>
    /// <param name="useSsl">The SSL setting.</param>
    /// <param name="port">The port, or <see langword="null"/> for the default.</param>
    /// <returns>The server record.</returns>
    public static PanelServerConnection Server(
        string? key = FakeVirtualizor.Key,
        string? password = FakeVirtualizor.Password,
        string? owner = "3",
        bool useSsl = true,
        int? port = null)
    {
        return new PanelServerConnection(PanelId, "virt-one", Host, null, port, useSsl, null, null, key, owner, password);
    }

    /// <summary>
    /// Builds the service of a reference.
    /// </summary>
    /// <param name="reference">The reference, or <see langword="null"/> for a create.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(ServiceId, reference);
    }

    /// <summary>
    /// Builds the context of an operation on one server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(FakeServer server)
    {
        return new PanelAccountContext(Server(), Service(Reference(server)));
    }

    /// <summary>
    /// Builds the context of an operation on a reference the panel does not hold.
    /// </summary>
    /// <returns>The context.</returns>
    public static PanelAccountContext OnUnknown()
    {
        return new PanelAccountContext(Server(), Service("999999"));
    }

    /// <summary>
    /// Writes the reference of a server as the host keeps it.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The reference.</returns>
    public static string Reference(FakeServer server)
    {
        return VirtualizorIds.Format(server.Id);
    }

    /// <summary>
    /// Builds a create for the sample client with the plan and template of the documented create sample.
    /// </summary>
    /// <param name="name">The server name the host chose.</param>
    /// <param name="plan">The plan id.</param>
    /// <param name="image">The image id.</param>
    /// <param name="sshKey">An SSH public key, or <see langword="null"/>.</param>
    /// <param name="options">The product options, or <see langword="null"/>.</param>
    /// <returns>The context.</returns>
    public static VirtualServerCreateContext Create(
        string name = "web01.example.com",
        string plan = "5",
        string image = "1093",
        string? sshKey = null,
        IReadOnlyDictionary<string, string>? options = null)
    {
        return new VirtualServerCreateContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", "owner@example.test", "Sample Client"),
            new PanelPackage(plan),
            image,
            name,
            SamplePassword,
            sshKey)
        {
            ProductOptions = options,
        };
    }

    /// <summary>
    /// Builds a rebuild of a server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="image">The image id.</param>
    /// <returns>The context.</returns>
    public static VirtualServerRebuildContext Rebuild(FakeServer server, string image = "1093")
    {
        return new VirtualServerRebuildContext(Server(), Service(Reference(server)), image, SamplePassword);
    }

    /// <summary>
    /// Tells whether a mark is set, reading the store the way the provider does.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="mark">The mark.</param>
    /// <returns><see langword="true"/> when the mark is set.</returns>
    public async Task<bool> IsMarkedAsync(FakeServer server, VirtualizorMark mark)
    {
        return await Store.GetAsync(VirtualizorMarkKeys.For(PanelId, server.Id, mark), CancellationToken.None) is not null;
    }

    /// <summary>
    /// Sets a mark, as if the provider had set it earlier.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="mark">The mark.</param>
    /// <param name="value">The value of the mark.</param>
    /// <returns>A task that completes when the mark is in the store.</returns>
    public Task MarkAsync(FakeServer server, VirtualizorMark mark, string value = VirtualizorMarkKeys.SetValue)
    {
        return Store.SetAsync(VirtualizorMarkKeys.For(PanelId, server.Id, mark), value, CancellationToken.None);
    }

    /// <summary>
    /// Records the hostname the sample service was created with, as the provider does before a create.
    /// </summary>
    /// <param name="hostname">The hostname.</param>
    /// <returns>A task that completes when the record is in the store.</returns>
    public Task RecordCreateAsync(string hostname)
    {
        return Store.SetAsync(VirtualizorMarkKeys.Create(PanelId, ServiceId), hostname, CancellationToken.None);
    }

    /// <summary>
    /// Collects every text a secret could leak into: the log lines.
    /// </summary>
    /// <returns>The texts.</returns>
    public string LoggedText()
    {
        return string.Join('\n', Log.Lines);
    }
}
