namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// The traffic of a virtual server in the current month, as <c>act=vsbandwidth</c> reports it in its <c>vpsusage</c>
/// row: <c>used</c> and <c>limit</c> in megabytes (the documented sample gives <c>used</c> 24576 next to
/// <c>used_gb</c> 24.00, so a gigabyte is 1024 of them).
/// </summary>
/// <param name="UsedMb">The traffic used, in megabytes.</param>
/// <param name="LimitMb">The monthly allowance in megabytes; 0 means unlimited.</param>
public sealed record VirtualizorBandwidth(long UsedMb, long LimitMb);
