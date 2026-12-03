using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// A virtual server as the plugin reads it: its power state from <c>act=vs&amp;vs_status</c> and the rest from
/// <c>act=managevps</c>.
/// </summary>
/// <param name="Id">The panel's <c>vpsid</c>.</param>
/// <param name="Hostname">The hostname of the server.</param>
/// <param name="OwnerId">The <c>uid</c> of the user the server belongs to.</param>
/// <param name="NodeId">The <c>serid</c> of the node the server runs on.</param>
/// <param name="Power">The power state.</param>
/// <param name="IpAddress">The first IPv4 address of the server, or <see langword="null"/> when it has none.</param>
/// <param name="Ipv6Address">The first IPv6 address of the server, or <see langword="null"/> when it has none.</param>
/// <param name="RamMb">The memory of the server in megabytes, or <see langword="null"/> when not given.</param>
/// <param name="DiskGb">The disk of the server in gigabytes, or <see langword="null"/> when not given.</param>
public sealed record VirtualizorServer(
    int Id,
    string Hostname,
    int OwnerId,
    int NodeId,
    VirtualizorPowerState Power,
    string? IpAddress,
    string? Ipv6Address,
    long? RamMb,
    long? DiskGb);
