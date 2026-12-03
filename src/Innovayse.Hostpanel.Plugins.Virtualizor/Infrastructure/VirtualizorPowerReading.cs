using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

/// <summary>
/// The power state of one read of <c>act=vs&amp;vs_status</c>, as a reference type a result can carry.
/// </summary>
/// <param name="State">The state.</param>
internal sealed record VirtualizorPowerReading(VirtualizorPowerState State);
