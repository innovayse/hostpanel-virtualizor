namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// What a create sends to <c>act=addvs</c>. The root password is a secret: <see cref="ToString"/> never prints it.
/// </summary>
public sealed class VirtualizorNewServer
{
    /// <summary>
    /// Initializes what to create.
    /// </summary>
    /// <param name="ownerId">The <c>uid</c> of the user the server is created for.</param>
    /// <param name="nodeId">The <c>serid</c> of the node to create the server on.</param>
    /// <param name="planId">The <c>plid</c> of the plan.</param>
    /// <param name="osId">The <c>osid</c> of the OS template.</param>
    /// <param name="hostname">The hostname, checked by <see cref="VirtualizorNames"/>.</param>
    /// <param name="rootPassword">The root password the host chose. Secret.</param>
    /// <param name="sshKey">An SSH public key on one line to add for root, or <see langword="null"/> for none.</param>
    /// <param name="ipv4Count">How many IPv4 addresses the panel allocates from its pools.</param>
    public VirtualizorNewServer(
        int ownerId,
        int nodeId,
        int planId,
        int osId,
        string hostname,
        string rootPassword,
        string? sshKey,
        int ipv4Count)
    {
        OwnerId = ownerId;
        NodeId = nodeId;
        PlanId = planId;
        OsId = osId;
        Hostname = hostname;
        RootPassword = rootPassword;
        SshKey = sshKey;
        Ipv4Count = ipv4Count;
    }

    /// <summary>
    /// Gets the <c>uid</c> of the user the server is created for.
    /// </summary>
    public int OwnerId { get; }

    /// <summary>
    /// Gets the <c>serid</c> of the node.
    /// </summary>
    public int NodeId { get; }

    /// <summary>
    /// Gets the <c>plid</c> of the plan.
    /// </summary>
    public int PlanId { get; }

    /// <summary>
    /// Gets the <c>osid</c> of the OS template.
    /// </summary>
    public int OsId { get; }

    /// <summary>
    /// Gets the hostname.
    /// </summary>
    public string Hostname { get; }

    /// <summary>
    /// Gets the root password. Secret: it is sent in the form body only, never logged and never printed.
    /// </summary>
    public string RootPassword { get; }

    /// <summary>
    /// Gets the SSH public key, or <see langword="null"/>.
    /// </summary>
    public string? SshKey { get; }

    /// <summary>
    /// Gets how many IPv4 addresses the panel allocates.
    /// </summary>
    public int Ipv4Count { get; }

    /// <summary>
    /// Describes the create without its password.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"VirtualizorNewServer {{ OwnerId = {OwnerId}, NodeId = {NodeId}, PlanId = {PlanId}, OsId = {OsId}, "
            + $"Hostname = {Hostname}, RootPassword = ***, Ipv4Count = {Ipv4Count} }}";
    }
}
