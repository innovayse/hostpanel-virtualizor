namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;

/// <summary>
/// The names of the Admin API calls (<c>act</c>), their arguments and the members of their answers, exactly as the
/// documentation writes them, in one place.
/// </summary>
internal static class VirtualizorActs
{
    /// <summary>The argument that names the call.</summary>
    public const string Act = "act";

    /// <summary>The argument that carries the admin API key.</summary>
    public const string AdminKey = "adminapikey";

    /// <summary>The argument that carries the admin API password.</summary>
    public const string AdminPassword = "adminapipass";

    /// <summary>The argument that asks for the answer format.</summary>
    public const string Format = "api";

    /// <summary>The value of <see cref="Format"/> for JSON.</summary>
    public const string Json = "json";

    /// <summary>The argument that carries the per request signature.</summary>
    public const string Signature = "apikey";

    /// <summary>The call that lists servers, reads their power state and starts, stops, suspends or deletes one.</summary>
    public const string Servers = "vs";

    /// <summary>The call that reads one server.</summary>
    public const string ManageServer = "managevps";

    /// <summary>The call that creates a server.</summary>
    public const string AddServer = "addvs";

    /// <summary>The call that changes the resources of a server.</summary>
    public const string EditServer = "editvs";

    /// <summary>The call that reinstalls a server.</summary>
    public const string Rebuild = "rebuild";

    /// <summary>The call that lists plans.</summary>
    public const string Plans = "plans";

    /// <summary>The call that lists OS templates.</summary>
    public const string Templates = "ostemplates";

    /// <summary>The call that reports the traffic of servers.</summary>
    public const string Bandwidth = "vsbandwidth";

    /// <summary>The call that reads the VNC console details of a server.</summary>
    public const string Vnc = "vnc";

    /// <summary>The argument of <see cref="Vnc"/> that carries the <c>vpsid</c>.</summary>
    public const string VncServer = "novnc";

    /// <summary>The call that lists background tasks.</summary>
    public const string Tasks = "tasks";

    /// <summary>The task action of a rebuild.</summary>
    public const string RebuildTaskAction = "rebuildvs";

    /// <summary>The argument of a page number.</summary>
    public const string Page = "page";

    /// <summary>The argument of a page size.</summary>
    public const string PageSize = "reslen";

    /// <summary>The argument and form field of a server id.</summary>
    public const string VpsId = "vpsid";

    /// <summary>The argument and form field of a node id.</summary>
    public const string NodeId = "serid";

    /// <summary>The argument that asks for the power state of servers.</summary>
    public const string Status = "vs_status";

    /// <summary>The argument of a power action.</summary>
    public const string Action = "action";

    /// <summary>The power action that starts a server.</summary>
    public const string Start = "start";

    /// <summary>The power action that stops a server.</summary>
    public const string Stop = "stop";

    /// <summary>The power action that restarts a server.</summary>
    public const string Restart = "restart";

    /// <summary>The argument that suspends a server.</summary>
    public const string Suspend = "suspend";

    /// <summary>The argument that lifts a suspension.</summary>
    public const string Unsuspend = "unsuspend";

    /// <summary>The argument that deletes a server.</summary>
    public const string Delete = "delete";

    /// <summary>The argument that filters the traffic report by server.</summary>
    public const string VmIds = "vm_ids";

    /// <summary>The argument that filters tasks by action.</summary>
    public const string TaskAction = "action";

    /// <summary>The argument that filters tasks by state.</summary>
    public const string TaskStatus = "status";

    /// <summary>The argument that names the sort column.</summary>
    public const string SortColumn = "sortcolumn";

    /// <summary>The argument that names the sort direction.</summary>
    public const string SortBy = "sortby";

    /// <summary>The sort column of a task id.</summary>
    public const string TaskId = "actid";

    /// <summary>The descending sort direction.</summary>
    public const string Descending = "desc";

    /// <summary>The answer member of a refusal.</summary>
    public const string Error = "error";

    /// <summary>The answer member of a successful write.</summary>
    public const string Done = "done";
}
