namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// The keys of the plugin settings declared in <c>plugin.json</c>, written once here so the manifest and the code
/// cannot disagree.
/// </summary>
public static class VirtualizorConfigKeys
{
    /// <summary>
    /// The Virtualizor server id (<c>serid</c>) of the node a server is created on when the product names none. Empty
    /// means the master node, <c>0</c>.
    /// </summary>
    public const string ServerId = "serverId";
}
