namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// The answer of <c>act=addvs</c>: the id of the new virtual server, read from <c>vs_info.vpsid</c>.
/// </summary>
/// <param name="Id">The panel's <c>vpsid</c>.</param>
public sealed record VirtualizorCreatedServer(int Id);
