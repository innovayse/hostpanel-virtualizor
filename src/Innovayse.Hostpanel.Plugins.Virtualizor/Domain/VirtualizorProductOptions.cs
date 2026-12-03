namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// The product options a create reads. <c>serverId</c> names the node (<c>serid</c>) the server is created on and
/// replaces the plugin setting; <c>ipv4</c> is how many IPv4 addresses the panel allocates, 0 to
/// <see cref="MaxIpv4"/>, 1 by default. Any other key is ignored. A value that is not exactly one of the accepted forms
/// makes the whole set invalid, so a create never runs on a guess.
/// </summary>
/// <param name="NodeId">The node, or <see langword="null"/> when the product names none.</param>
/// <param name="Ipv4Count">How many IPv4 addresses to allocate.</param>
public sealed record VirtualizorProductOptions(int? NodeId, int Ipv4Count)
{
    /// <summary>
    /// The key of the node option.
    /// </summary>
    public const string ServerIdKey = "serverId";

    /// <summary>
    /// The key of the IPv4 count option.
    /// </summary>
    public const string Ipv4Key = "ipv4";

    /// <summary>
    /// The most IPv4 addresses a create asks for.
    /// </summary>
    public const int MaxIpv4 = 16;

    /// <summary>
    /// The IPv4 addresses a create asks for when the product says nothing.
    /// </summary>
    public const int DefaultIpv4 = 1;

    /// <summary>
    /// Reads the options of a product.
    /// </summary>
    /// <param name="options">The options the host sent, or <see langword="null"/> for none.</param>
    /// <returns>The options, or <see langword="null"/> when a value is not accepted.</returns>
    public static VirtualizorProductOptions? TryRead(IReadOnlyDictionary<string, string>? options)
    {
        int? node = null;
        var ipv4 = DefaultIpv4;
        if (options is null)
        {
            return new VirtualizorProductOptions(node, ipv4);
        }

        if (options.TryGetValue(ServerIdKey, out var nodeText))
        {
            if (!VirtualizorIds.TryParseNonNegative(nodeText, out var parsedNode))
            {
                return null;
            }

            node = parsedNode;
        }

        if (options.TryGetValue(Ipv4Key, out var ipv4Text))
        {
            if (!VirtualizorIds.TryParseNonNegative(ipv4Text, out var parsedIpv4) || parsedIpv4 > MaxIpv4)
            {
                return null;
            }

            ipv4 = parsedIpv4;
        }

        return new VirtualizorProductOptions(node, ipv4);
    }
}
