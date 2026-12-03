namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

/// <summary>
/// One background task the fake panel holds.
/// </summary>
/// <param name="Id">The <c>actid</c>.</param>
/// <param name="VpsId">The server the task is for.</param>
/// <param name="Action">The action name, for example <c>rebuildvs</c>.</param>
/// <param name="Status">The state as the <c>status</c> filter names it: 1 in progress, 2 completed, -1 errored.</param>
internal sealed record FakeTask(long Id, int VpsId, string Action, int Status);
