namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

/// <summary>
/// The state of a background task of the panel, as the <c>status</c> filter of <c>act=tasks</c> names it: <c>1</c> in
/// progress, <c>2</c> completed, <c>-1</c> errored. The plugin asks the panel to filter by state and never reads the
/// <c>status</c> of a returned row, because the documentation shows a completed row with <c>status</c> <c>1</c>. The
/// values are fixed.
/// </summary>
public enum VirtualizorTaskState
{
    /// <summary>
    /// The task is still running.
    /// </summary>
    InProgress = 1,

    /// <summary>
    /// The task finished.
    /// </summary>
    Completed = 2,

    /// <summary>
    /// The task failed.
    /// </summary>
    Errored = 3,
}
