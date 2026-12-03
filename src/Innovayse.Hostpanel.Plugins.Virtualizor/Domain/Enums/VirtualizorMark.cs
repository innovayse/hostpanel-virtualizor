namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

/// <summary>
/// The facts the plugin keeps about a virtual server in the host's plugin store, because the documented Admin API has
/// no field that reports them. The values are fixed.
/// </summary>
public enum VirtualizorMark
{
    /// <summary>
    /// The host suspended the server. The documented answers of the Admin API do not report a suspension, so the plugin
    /// keeps its own record of the suspensions it made.
    /// </summary>
    Suspended = 1,

    /// <summary>
    /// A rebuild was sent and its answer not seen. The value is the id of the newest rebuild task of the server before
    /// the call, so a repeat can tell the task of this rebuild from an older one and never erases the disk twice.
    /// </summary>
    Rebuilding = 2,
}
