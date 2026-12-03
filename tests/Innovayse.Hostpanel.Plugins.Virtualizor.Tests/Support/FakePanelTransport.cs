using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

/// <summary>
/// The fake of the host's transport: it hands the plugin a client that talks to the fake panel and records which form
/// of client the plugin asked for, because only the per server form lets the operator trust a self signed certificate
/// for that one panel.
/// </summary>
internal sealed class FakePanelTransport : IPanelTransport
{
    /// <summary>
    /// The handler every client talks to.
    /// </summary>
    private readonly HttpMessageHandler _panel;

    /// <summary>
    /// Initializes the transport.
    /// </summary>
    /// <param name="panel">The handler every client talks to.</param>
    public FakePanelTransport(HttpMessageHandler panel)
    {
        _panel = panel;
    }

    /// <summary>
    /// Gets how many clients the plugin asked for without naming a server.
    /// </summary>
    public int PlainClients { get; private set; }

    /// <summary>
    /// Gets the server records the plugin asked a client for.
    /// </summary>
    public List<PanelServerConnection> ServerClients { get; } = [];

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        PlainClients++;
        return new HttpClient(_panel, disposeHandler: false);
    }

    /// <inheritdoc/>
    public HttpClient CreateClient(PanelServerConnection server)
    {
        ServerClients.Add(server);
        return new HttpClient(_panel, disposeHandler: false);
    }
}
