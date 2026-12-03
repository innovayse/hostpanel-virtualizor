namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// One row of the server listing <c>act=vs</c>.
/// </summary>
/// <param name="Id">The panel's <c>vpsid</c>.</param>
/// <param name="Hostname">The hostname of the server.</param>
/// <param name="OwnerId">The <c>uid</c> of the user the server belongs to.</param>
/// <param name="IpAddress">The main address the row names, or <see langword="null"/> when it names none.</param>
public sealed record VirtualizorListedServer(int Id, string Hostname, int OwnerId, string? IpAddress);
