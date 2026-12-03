namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// Where a VNC client connects to reach the console of a virtual server, as <c>act=vnc</c> reports it in its
/// <c>info</c> member: <c>vnc_hostname</c>, <c>port</c> and <c>password</c>. The password is a secret:
/// <see cref="ToString"/> never prints it.
/// </summary>
/// <param name="Host">The host name or IP address of the VNC server.</param>
/// <param name="Port">The TCP port, from 1 to 65535.</param>
/// <param name="Password">The VNC password, or <see langword="null"/> when the panel gave none. Secret.</param>
public sealed record VirtualizorVnc(string Host, int Port, string? Password)
{
    /// <summary>
    /// Describes the endpoint without its password.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"VirtualizorVnc {{ Host = {Host}, Port = {Port}, Password = *** }}";
    }
}
