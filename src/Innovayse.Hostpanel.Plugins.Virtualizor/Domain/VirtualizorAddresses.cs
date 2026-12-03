using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// Picks the main addresses of a server from the <c>ips</c> list <c>act=managevps</c> answers, which mixes IPv4 and
/// IPv6 addresses in one list. Only text that parses as an address of the family is taken, so a value that is not an
/// address never reaches the host.
/// </summary>
public static class VirtualizorAddresses
{
    /// <summary>
    /// Finds the first IPv4 address of a list.
    /// </summary>
    /// <param name="addresses">The addresses in the order the panel gave them.</param>
    /// <returns>The address as the panel wrote it, or <see langword="null"/> when the list holds none.</returns>
    public static string? FirstIpv4(IEnumerable<string> addresses)
    {
        return First(addresses, AddressFamily.InterNetwork);
    }

    /// <summary>
    /// Finds the first IPv6 address of a list.
    /// </summary>
    /// <param name="addresses">The addresses in the order the panel gave them.</param>
    /// <returns>The address as the panel wrote it, or <see langword="null"/> when the list holds none.</returns>
    public static string? FirstIpv6(IEnumerable<string> addresses)
    {
        return First(addresses, AddressFamily.InterNetworkV6);
    }

    /// <summary>
    /// Finds the first address of one family.
    /// </summary>
    /// <param name="addresses">The addresses.</param>
    /// <param name="family">The family.</param>
    /// <returns>The address, or <see langword="null"/>.</returns>
    private static string? First(IEnumerable<string> addresses, AddressFamily family)
    {
        return addresses.FirstOrDefault(
            text => IPAddress.TryParse(text, out var address) && address.AddressFamily == family);
    }
}
