namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

/// <summary>
/// The power state <c>act=vs&amp;vs_status</c> reports for a virtual server: <c>1</c> running, <c>0</c> stopped. The
/// values are fixed.
/// </summary>
public enum VirtualizorPowerState
{
    /// <summary>
    /// The server is running (<c>1</c>).
    /// </summary>
    Running = 1,

    /// <summary>
    /// The server is stopped (<c>0</c>).
    /// </summary>
    Stopped = 2,
}
