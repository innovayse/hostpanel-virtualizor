using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

/// <summary>
/// The Admin API of one panel, as the documentation describes it. Every call goes through
/// <see cref="VirtualizorSender"/>; this class names the calls and reads their answers.
/// </summary>
internal sealed class VirtualizorApiClient : IVirtualizorApi
{
    /// <summary>
    /// The label of a server read.
    /// </summary>
    private const string GetServerOperation = "get server";

    /// <summary>
    /// The label of a listing.
    /// </summary>
    private const string ListServersOperation = "list servers";

    /// <summary>
    /// Sends the calls.
    /// </summary>
    private readonly VirtualizorSender _sender;

    /// <summary>
    /// The clock the waits are measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The page size, the page bound and the waits.
    /// </summary>
    private readonly VirtualizorLimits _limits;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="client">The client the host's transport made for the panel.</param>
    /// <param name="endpoint">Where the panel answers and the credentials.</param>
    /// <param name="time">The clock the deadlines and the waits are measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">The limits of the calls.</param>
    public VirtualizorApiClient(
        HttpClient client,
        VirtualizorEndpoint endpoint,
        TimeProvider time,
        ILogger logger,
        VirtualizorLimits limits)
    {
        _sender = new VirtualizorSender(client, endpoint, logger, limits, time);
        _time = time;
        _limits = limits;
        OwnerId = endpoint.OwnerId;
    }

    /// <inheritdoc/>
    public int OwnerId { get; }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<VirtualizorServer>> GetServerAsync(int id, CancellationToken ct)
    {
        var power = await ReadPowerAsync(id, ct);
        if (power.Failure is { } failed)
        {
            return VirtualizorResult<VirtualizorServer>.Fail(failed);
        }

        var details = await _sender.SendAsync(
            VirtualizorCall.Get(GetServerOperation, VirtualizorActs.ManageServer, Arg(VirtualizorActs.VpsId, id)),
            ct);
        if (details.Failure is { } refused)
        {
            return VirtualizorResult<VirtualizorServer>.Fail(refused);
        }

        var server = VirtualizorWireMapper.Server(details.Value.Root, id, power.Value.State);
        return server is null
            ? VirtualizorResult<VirtualizorServer>.Fail(VirtualizorFailure.NotFound)
            : VirtualizorResult<VirtualizorServer>.Accept(server);
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<VirtualizorPage<VirtualizorListedServer>>> ListServersAsync(
        int page,
        CancellationToken ct)
    {
        var listed = await _sender.SendAsync(
            VirtualizorCall.Get(
                ListServersOperation,
                VirtualizorActs.Servers,
                Arg(VirtualizorActs.Page, page),
                Arg(VirtualizorActs.PageSize, _limits.PageSize)),
            ct);
        if (listed.Failure is { } refused)
        {
            return VirtualizorResult<VirtualizorPage<VirtualizorListedServer>>.Fail(refused);
        }

        var rows = VirtualizorWireMapper.ListedServers(listed.Value.Root);
        var full = VirtualizorWireMapper.Rows(listed.Value.Root, "vs").Count() >= _limits.PageSize;
        return VirtualizorResult<VirtualizorPage<VirtualizorListedServer>>.Accept(
            new VirtualizorPage<VirtualizorListedServer>(rows, full));
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<IReadOnlyList<VirtualizorListedServer>>> FindByHostnameAsync(
        string hostname,
        CancellationToken ct)
    {
        var found = new Dictionary<int, VirtualizorListedServer>();
        for (var page = 1; page <= _limits.MaxPages; page++)
        {
            var listed = await ListServersAsync(page, ct);
            if (listed.Failure is { } refused)
            {
                return VirtualizorResult<IReadOnlyList<VirtualizorListedServer>>.Fail(refused);
            }

            var matches = listed.Value.Items.Where(
                server => server.OwnerId == OwnerId
                    && string.Equals(server.Hostname, hostname, StringComparison.OrdinalIgnoreCase));
            foreach (var match in matches)
            {
                found.TryAdd(match.Id, match);
            }

            if (!listed.Value.HasMore)
            {
                return VirtualizorResult<IReadOnlyList<VirtualizorListedServer>>.Accept(found.Values.ToList());
            }
        }

        throw new VirtualizorApiException(
            VirtualizorApiFailureKind.Unexpected,
            ListServersOperation,
            "the listing did not end within the pages the plugin reads");
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<IReadOnlyList<VirtualizorPlan>>> ListPlansAsync(CancellationToken ct)
    {
        // The documentation calls the first page 0 in the table and 1 in the sample; reading from 0 and keeping each
        // plan once is right either way, and a short page ends the listing.
        var plans = new Dictionary<int, VirtualizorPlan>();
        for (var page = 0; page <= _limits.MaxPages; page++)
        {
            var listed = await _sender.SendAsync(
                VirtualizorCall.Get(
                    "list plans",
                    VirtualizorActs.Plans,
                    Arg(VirtualizorActs.Page, page),
                    Arg(VirtualizorActs.PageSize, _limits.PageSize)),
                ct);
            if (listed.Failure is { } refused)
            {
                return VirtualizorResult<IReadOnlyList<VirtualizorPlan>>.Fail(refused);
            }

            foreach (var plan in VirtualizorWireMapper.Plans(listed.Value.Root))
            {
                plans.TryAdd(plan.Id, plan);
            }

            if (VirtualizorWireMapper.Rows(listed.Value.Root, "plans").Count() < _limits.PageSize)
            {
                return VirtualizorResult<IReadOnlyList<VirtualizorPlan>>.Accept(plans.Values.ToList());
            }
        }

        throw new VirtualizorApiException(
            VirtualizorApiFailureKind.Unexpected,
            "list plans",
            "the listing did not end within the pages the plugin reads");
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct)
    {
        var listed = await _sender.SendAsync(VirtualizorCall.Get("list templates", VirtualizorActs.Templates), ct);
        return listed.Failure is { } refused
            ? VirtualizorResult<IReadOnlyList<VirtualServerImage>>.Fail(refused)
            : VirtualizorResult<IReadOnlyList<VirtualServerImage>>.Accept(
                VirtualizorWireMapper.Images(listed.Value.Root));
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<VirtualizorCreatedServer>> CreateServerAsync(
        VirtualizorNewServer server,
        CancellationToken ct)
    {
        const string operation = "create server";
        var form = new List<KeyValuePair<string, string>>
        {
            Arg("addvps", 1),
            Arg("uid", server.OwnerId),
            Arg(VirtualizorActs.NodeId, server.NodeId),
            Arg("plid", server.PlanId),
            Arg("osid", server.OsId),
            new("hostname", server.Hostname),
            new("rootpass", server.RootPassword),
            Arg("num_ips", server.Ipv4Count),
        };
        if (server.SshKey is { } key)
        {
            form.Add(new("ssh_options", "add_ssh_keys"));
            form.Add(new("sshkey", key));
        }

        var created = await _sender.SendAsync(
            VirtualizorCall.Post(operation, [new(VirtualizorActs.Act, VirtualizorActs.AddServer)], form),
            ct);
        if (created.Failure is { } refused)
        {
            return VirtualizorResult<VirtualizorCreatedServer>.Fail(refused);
        }

        var id = VirtualizorWireMapper.CreatedId(created.Value.Root)
            ?? throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                operation,
                "the answer names no new server");
        return VirtualizorResult<VirtualizorCreatedServer>.Accept(new VirtualizorCreatedServer(id));
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult> StartAsync(VirtualizorServer server, CancellationToken ct)
    {
        var sent = await PowerAsync("start server", VirtualizorActs.Start, server, ct);
        return sent.Failure is null ? await WaitForPowerAsync(server.Id, VirtualizorPowerState.Running, ct) : sent;
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult> StopAsync(VirtualizorServer server, CancellationToken ct)
    {
        var sent = await PowerAsync("stop server", VirtualizorActs.Stop, server, ct);
        return sent.Failure is null ? await WaitForPowerAsync(server.Id, VirtualizorPowerState.Stopped, ct) : sent;
    }

    /// <inheritdoc/>
    public Task<VirtualizorResult> RestartAsync(VirtualizorServer server, CancellationToken ct)
    {
        return PowerAsync("restart server", VirtualizorActs.Restart, server, ct);
    }

    /// <inheritdoc/>
    public Task<VirtualizorResult> SuspendAsync(int id, CancellationToken ct)
    {
        return SendOnlyAsync(
            VirtualizorCall.Get("suspend server", VirtualizorActs.Servers, Arg(VirtualizorActs.Suspend, id)),
            ct);
    }

    /// <inheritdoc/>
    public Task<VirtualizorResult> UnsuspendAsync(int id, CancellationToken ct)
    {
        return SendOnlyAsync(
            VirtualizorCall.Get("unsuspend server", VirtualizorActs.Servers, Arg(VirtualizorActs.Unsuspend, id)),
            ct);
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult> DeleteAsync(int id, CancellationToken ct)
    {
        var sent = await SendOnlyAsync(
            VirtualizorCall.Get("delete server", VirtualizorActs.Servers, Arg(VirtualizorActs.Delete, id)),
            ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        return await WaitAsync(
            async () => (await ReadPowerAsync(id, ct)).Failure == VirtualizorFailure.NotFound,
            ct);
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult> RebuildAsync(
        int id,
        int osId,
        string rootPassword,
        string? sshKey,
        CancellationToken ct)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            Arg("reos", 1),
            Arg(VirtualizorActs.VpsId, id),
            Arg("osid", osId),
            new("newpass", rootPassword),
            new("conf", rootPassword),
        };
        if (sshKey is { } key)
        {
            form.Add(new("sshkey", key));
        }

        return await WriteAsync(
            VirtualizorCall.Post("rebuild server", [new(VirtualizorActs.Act, VirtualizorActs.Rebuild)], form),
            ct);
    }

    /// <inheritdoc/>
    public Task<VirtualizorResult> ApplyPlanAsync(int id, VirtualizorPlan plan, CancellationToken ct)
    {
        var form = new List<KeyValuePair<string, string>> { Arg(VirtualizorActs.VpsId, id), Arg("editvps", 1) };
        if (plan.RamMb is { } ram)
        {
            form.Add(Arg("ram", ram));
        }

        if (plan.SpaceGb is { } space)
        {
            form.Add(Arg("space", space));
        }

        if (plan.Cores is { } cores)
        {
            form.Add(Arg("cores", cores));
        }

        return WriteAsync(
            VirtualizorCall.Post(
                "change plan",
                [new(VirtualizorActs.Act, VirtualizorActs.EditServer), Arg(VirtualizorActs.VpsId, id)],
                form),
            ct);
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<VirtualizorBandwidth>> GetBandwidthAsync(int id, CancellationToken ct)
    {
        var read = await _sender.SendAsync(
            VirtualizorCall.Get("read bandwidth", VirtualizorActs.Bandwidth, Arg(VirtualizorActs.VmIds, id)),
            ct);
        if (read.Failure is { } refused)
        {
            return VirtualizorResult<VirtualizorBandwidth>.Fail(refused);
        }

        return VirtualizorWireMapper.Bandwidth(read.Value.Root, id) is { } bandwidth
            ? VirtualizorResult<VirtualizorBandwidth>.Accept(bandwidth)
            : VirtualizorResult<VirtualizorBandwidth>.Fail(VirtualizorFailure.NotFound);
    }

    /// <inheritdoc/>
    public async Task<VirtualizorResult<VirtualizorVnc>> GetVncAsync(int id, CancellationToken ct)
    {
        var read = await _sender.SendAsync(
            VirtualizorCall.Get("read vnc", VirtualizorActs.Vnc, Arg(VirtualizorActs.VncServer, id)),
            ct);
        if (read.Failure is { } refused)
        {
            return VirtualizorResult<VirtualizorVnc>.Fail(refused);
        }

        return VirtualizorWireMapper.Vnc(read.Value.Root) is { } vnc
            ? VirtualizorResult<VirtualizorVnc>.Accept(vnc)
            : VirtualizorResult<VirtualizorVnc>.Fail(VirtualizorFailure.Refused);
    }

    /// <inheritdoc/>
    public async Task<long> NewestRebuildTaskAsync(int id, CancellationToken ct)
    {
        return await NewestTaskAsync(id, null, ct) ?? 0;
    }

    /// <inheritdoc/>
    public async Task<VirtualizorTaskState?> RebuildTaskStateAsync(int id, long afterTaskId, CancellationToken ct)
    {
        // An error or a completion is final, so they are looked for before a task in progress.
        foreach (var state in new[] { VirtualizorTaskState.Errored, VirtualizorTaskState.Completed, VirtualizorTaskState.InProgress })
        {
            if (await NewestTaskAsync(id, state, ct) is { } task && task > afterTaskId)
            {
                return state;
            }
        }

        return null;
    }

    /// <summary>
    /// Builds an argument from a number.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The number.</param>
    /// <returns>The argument.</returns>
    private static KeyValuePair<string, string> Arg(string name, long value)
    {
        return new(name, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Writes the word of a task state as the <c>status</c> filter of <c>act=tasks</c> takes it.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns><c>1</c>, <c>2</c> or <c>-1</c>.</returns>
    /// <exception cref="InvalidOperationException">The state is a value this code does not handle.</exception>
    private static string TaskStatusWord(VirtualizorTaskState state)
    {
        return state switch
        {
            VirtualizorTaskState.InProgress => "1",
            VirtualizorTaskState.Completed => "2",
            VirtualizorTaskState.Errored => "-1",
            _ => throw new InvalidOperationException("The task state is a value this code does not handle."),
        };
    }

    /// <summary>
    /// Reads the power state of a server.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state, <c>NotFound</c> when the status map has no entry for the server, or <c>Refused</c>.</returns>
    /// <exception cref="VirtualizorApiException">The entry is neither <c>1</c> nor <c>0</c>.</exception>
    private async Task<VirtualizorResult<VirtualizorPowerReading>> ReadPowerAsync(int id, CancellationToken ct)
    {
        var read = await _sender.SendAsync(
            VirtualizorCall.Get(GetServerOperation, VirtualizorActs.Servers, Arg(VirtualizorActs.Status, id)),
            ct);
        if (read.Failure is { } refused)
        {
            return VirtualizorResult<VirtualizorPowerReading>.Fail(refused);
        }

        if (VirtualizorWireMapper.PowerWord(read.Value.Root, id) is not { } word)
        {
            return VirtualizorResult<VirtualizorPowerReading>.Fail(VirtualizorFailure.NotFound);
        }

        var state = VirtualizorWireMapper.Power(word)
            ?? throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                GetServerOperation,
                "the panel reported a power state the plugin does not know");
        return VirtualizorResult<VirtualizorPowerReading>.Accept(new VirtualizorPowerReading(state));
    }

    /// <summary>
    /// Sends a power action of <c>act=vs</c>.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="action">The action word.</param>
    /// <param name="server">The server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Refused</c>.</returns>
    private Task<VirtualizorResult> PowerAsync(
        string operation,
        string action,
        VirtualizorServer server,
        CancellationToken ct)
    {
        return SendOnlyAsync(
            VirtualizorCall.Get(
                operation,
                VirtualizorActs.Servers,
                new(VirtualizorActs.Action, action),
                Arg(VirtualizorActs.NodeId, server.NodeId),
                Arg(VirtualizorActs.VpsId, server.Id)),
            ct);
    }

    /// <summary>
    /// Sends a call whose answer carries nothing the plugin needs.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Refused</c>.</returns>
    private async Task<VirtualizorResult> SendOnlyAsync(VirtualizorCall call, CancellationToken ct)
    {
        var answer = await _sender.SendAsync(call, ct);
        return answer.Failure is { } refused ? VirtualizorResult.Fail(refused) : VirtualizorResult.Accept();
    }

    /// <summary>
    /// Sends a write whose success the documentation marks with <c>done</c>.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Refused</c>.</returns>
    /// <exception cref="VirtualizorApiException">The answer has neither an error nor <c>done</c>.</exception>
    private async Task<VirtualizorResult> WriteAsync(VirtualizorCall call, CancellationToken ct)
    {
        var answer = await _sender.SendAsync(call, ct);
        if (answer.Failure is { } refused)
        {
            return VirtualizorResult.Fail(refused);
        }

        return answer.Value.IsDone
            ? VirtualizorResult.Accept()
            : throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                call.Operation,
                "the answer reports neither success nor an error");
    }

    /// <summary>
    /// Waits until a server shows a power state.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="wanted">The state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Unfinished</c> when the wait ended first.</returns>
    private Task<VirtualizorResult> WaitForPowerAsync(int id, VirtualizorPowerState wanted, CancellationToken ct)
    {
        return WaitAsync(
            async () =>
            {
                var power = await ReadPowerAsync(id, ct);
                return power.Failure is null && power.Value.State == wanted;
            },
            ct);
    }

    /// <summary>
    /// Reads a condition until it holds or the bounded wait ends, pausing between two reads. The wait is measured on
    /// the clock, reads included.
    /// </summary>
    /// <param name="holds">Reads the condition.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>Unfinished</c>.</returns>
    private async Task<VirtualizorResult> WaitAsync(Func<Task<bool>> holds, CancellationToken ct)
    {
        var deadline = _time.GetUtcNow() + _limits.ChangeWait;
        while (true)
        {
            if (await holds())
            {
                return VirtualizorResult.Accept();
            }

            if (_time.GetUtcNow() + _limits.PollInterval > deadline)
            {
                return VirtualizorResult.Fail(VirtualizorFailure.Unfinished);
            }

            await Task.Delay(_limits.PollInterval, _time, ct);
        }
    }

    /// <summary>
    /// Finds the newest rebuild task of a server, in one state or in any.
    /// </summary>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <param name="state">The state to filter on, or <see langword="null"/> for any.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The task id, or <see langword="null"/> when no task matches.</returns>
    /// <exception cref="VirtualizorApiException">The panel refused the listing.</exception>
    private async Task<long?> NewestTaskAsync(int id, VirtualizorTaskState? state, CancellationToken ct)
    {
        const string operation = "list tasks";
        var arguments = new List<KeyValuePair<string, string>>
        {
            new(VirtualizorActs.Act, VirtualizorActs.Tasks),
            Arg(VirtualizorActs.VpsId, id),
            new(VirtualizorActs.TaskAction, VirtualizorActs.RebuildTaskAction),
            new(VirtualizorActs.SortColumn, VirtualizorActs.TaskId),
            new(VirtualizorActs.SortBy, VirtualizorActs.Descending),
            Arg(VirtualizorActs.PageSize, 1),
        };
        if (state is { } filter)
        {
            arguments.Add(new(VirtualizorActs.TaskStatus, TaskStatusWord(filter)));
        }

        var listed = await _sender.SendAsync(new VirtualizorCall(operation, arguments, null), ct);
        if (listed.Failure is not null)
        {
            throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                operation,
                "the panel refused to list the tasks of the server");
        }

        var newest = VirtualizorWireMapper.NewestTask(listed.Value.Root);
        return newest > 0 ? newest : null;
    }
}
