namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

/// <summary>
/// One virtual server the fake panel holds.
/// </summary>
internal sealed class FakeServer
{
    /// <summary>
    /// Gets or sets the <c>vpsid</c>.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the hostname.
    /// </summary>
    public string Hostname { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the <c>uid</c> of the owner.
    /// </summary>
    public int OwnerId { get; set; }

    /// <summary>
    /// Gets or sets the <c>serid</c> of the node.
    /// </summary>
    public int NodeId { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the server runs.
    /// </summary>
    public bool Running { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the panel suspended the server.
    /// </summary>
    public bool Suspended { get; set; }

    /// <summary>
    /// Gets or sets the memory in megabytes.
    /// </summary>
    public long Ram { get; set; } = 1024;

    /// <summary>
    /// Gets or sets the disk in gigabytes.
    /// </summary>
    public long Space { get; set; } = 20;

    /// <summary>
    /// Gets or sets the cores.
    /// </summary>
    public int Cores { get; set; } = 2;

    /// <summary>
    /// Gets or sets the <c>osid</c> the server runs.
    /// </summary>
    public int OsId { get; set; }

    /// <summary>
    /// Gets the addresses, IPv4 and IPv6 mixed as the panel lists them.
    /// </summary>
    public List<string> Ips { get; } = [];

    /// <summary>
    /// Gets or sets the root password the panel last applied. Synthetic.
    /// </summary>
    public string RootPassword { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the traffic used this month in megabytes.
    /// </summary>
    public long BandwidthUsedMb { get; set; }

    /// <summary>
    /// Gets or sets the monthly traffic allowance in megabytes; 0 is unlimited.
    /// </summary>
    public long BandwidthLimitMb { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the panel reports VNC details for the server; when not, <c>act=vnc</c> answers a refusal.
    /// </summary>
    public bool VncEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the <c>vnc_hostname</c> the panel reports. Synthetic.
    /// </summary>
    public string VncHost { get; set; } = "192.0.2.10";

    /// <summary>
    /// Gets or sets the <c>port</c> the panel reports.
    /// </summary>
    public int VncPort { get; set; } = 5910;

    /// <summary>
    /// Gets or sets the VNC <c>password</c> the panel reports. Synthetic.
    /// </summary>
    public string VncPassword { get; set; } = "Sample-vnc-pass-58";
}
