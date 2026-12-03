namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// One plan of <c>act=plans</c>.
/// </summary>
/// <param name="Id">The panel's <c>plid</c>.</param>
/// <param name="Name">The <c>plan_name</c>.</param>
/// <param name="Cores">The <c>cores</c>, or <see langword="null"/> when not given.</param>
/// <param name="RamMb">The <c>ram</c> in megabytes, or <see langword="null"/> when not given.</param>
/// <param name="SpaceGb">The <c>space</c> in gigabytes, or <see langword="null"/> when not given.</param>
public sealed record VirtualizorPlan(int Id, string Name, int? Cores, long? RamMb, long? SpaceGb);
