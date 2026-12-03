namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;

/// <summary>
/// How much of an answer the plugin reads and for how long, how long it waits for a power change or a delete to show,
/// and how many pages of a listing it reads. An answer larger than the size limit, or not complete by the deadline, is
/// thrown, so a slow or endless panel cannot hold a worker.
/// </summary>
/// <param name="Deadline">The longest the headers of an answer, and again its body, may take.</param>
/// <param name="MaxBodyBytes">The most bytes of an answer the plugin reads.</param>
/// <param name="PollInterval">The pause between two reads of a server whose state is changing.</param>
/// <param name="ChangeWait">The longest the plugin waits for a power change or a delete to show, reads included.</param>
/// <param name="PageSize">The rows the plugin asks for on one page of a listing.</param>
/// <param name="MaxPages">The most pages of one listing the plugin reads before it gives up.</param>
internal sealed record VirtualizorLimits(
    TimeSpan Deadline,
    int MaxBodyBytes,
    TimeSpan PollInterval,
    TimeSpan ChangeWait,
    int PageSize,
    int MaxPages)
{
    /// <summary>
    /// Gets the limits a provider uses: 30 seconds per call, 4 MiB per answer, a read every 3 seconds for at most 90
    /// seconds, and pages of 50 rows, at most 400 of them.
    /// </summary>
    public static VirtualizorLimits Default { get; } = new(
        TimeSpan.FromSeconds(30),
        4 * 1024 * 1024,
        TimeSpan.FromSeconds(3),
        TimeSpan.FromSeconds(90),
        50,
        400);
}
