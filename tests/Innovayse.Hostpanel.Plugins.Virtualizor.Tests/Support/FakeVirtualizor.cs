using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Support;

/// <summary>
/// A fake Virtualizor Admin API written from the vendor documentation: the same address (<c>/index.php</c> with
/// <c>act</c>), the same credentials in the query (<c>adminapikey</c>, <c>adminapipass</c> and the <c>apikey</c>
/// signature), HTTP 200 with an <c>error</c> member for a refusal, and answer bodies shaped like the documented samples
/// (ids keyed as text, numbers written as text, an empty list written as <c>[]</c>). It keeps a few servers, plans,
/// templates and tasks, records every request and can be told to misbehave. No network is used.
/// </summary>
internal sealed class FakeVirtualizor : HttpMessageHandler
{
    /// <summary>
    /// The admin API key the fake accepts; synthetic.
    /// </summary>
    public const string Key = "Sample-api-key-31";

    /// <summary>
    /// The admin API password the fake accepts; synthetic.
    /// </summary>
    public const string Password = "Sample-api-pass-77";

    /// <summary>
    /// The <c>uid</c> of the owner the server record names, as in the documented create sample.
    /// </summary>
    public const int Owner = 3;

    /// <summary>
    /// The <c>uid</c> of another user of the panel.
    /// </summary>
    public const int OtherUser = 12;

    /// <summary>
    /// The plan of the documented create sample.
    /// </summary>
    public const int PlanId = 5;

    /// <summary>
    /// The OS template of the documented create sample.
    /// </summary>
    public const int OsId = 1093;

    /// <summary>
    /// The text of every refusal; it echoes a value on purpose, to prove the plugin never reads it.
    /// </summary>
    public const string RefusalText = "You have reached the maximum number of VPS for this user";

    /// <summary>
    /// The next <c>vpsid</c> the fake hands out.
    /// </summary>
    private int _nextId = 101;

    /// <summary>
    /// The next <c>actid</c> the fake hands out.
    /// </summary>
    private long _nextTask = 600;

    /// <summary>
    /// Gets every request, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets the servers of the panel.
    /// </summary>
    public List<FakeServer> Servers { get; } = [];

    /// <summary>
    /// Gets the background tasks of the panel.
    /// </summary>
    public List<FakeTask> Tasks { get; } = [];

    /// <summary>
    /// Gets the plans: the documented sample plan and the plan of the documented create sample.
    /// </summary>
    public List<(int Id, string Name, long Ram, long Space, int Cores)> Plans { get; } =
    [
        (1, "small_lxc", 1024, 5, 2),
        (PlanId, "kvm-2g", 2048, 50, 4),
    ];

    /// <summary>
    /// Gets or sets a value indicating whether a start or a stop is accepted but never shows.
    /// </summary>
    public bool IgnorePowerChanges { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a deleted server goes on being reported.
    /// </summary>
    public bool KeepDeleted { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a create is refused, as the panel refuses one over a user's limit.
    /// </summary>
    public bool RefuseCreate { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the server listing is refused once a create has been sent.
    /// </summary>
    public bool RefuseListingAfterCreate { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the connection drops after a create was carried out.
    /// </summary>
    public bool DropCreateAnswer { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the connection drops after a rebuild was queued.
    /// </summary>
    public bool DropRebuildAnswer { get; set; }

    /// <summary>
    /// Gets or sets the state a queued rebuild task gets: 1 in progress, 2 completed, -1 errored.
    /// </summary>
    public int RebuildTaskStatus { get; set; } = 2;

    /// <summary>
    /// Gets or sets a value indicating whether every request fails to connect.
    /// </summary>
    public bool Unreachable { get; set; }

    /// <summary>
    /// Gets or sets an HTTP status every request is answered with instead of the panel's answer.
    /// </summary>
    public HttpStatusCode? ForcedStatus { get; set; }

    /// <summary>
    /// Gets or sets a body every request is answered with instead of the panel's answer.
    /// </summary>
    public string? ForcedBody { get; set; }

    /// <summary>
    /// Adds a server.
    /// </summary>
    /// <param name="hostname">The hostname.</param>
    /// <param name="running">Whether it runs.</param>
    /// <param name="owner">The owner.</param>
    /// <returns>The server.</returns>
    public FakeServer AddServer(string hostname, bool running = true, int owner = Owner)
    {
        var server = new FakeServer
        {
            Id = _nextId++,
            Hostname = hostname,
            OwnerId = owner,
            Running = running,
            OsId = OsId,
            BandwidthUsedMb = 24576,
            BandwidthLimitMb = 512000,
        };
        server.Ips.Add("203.0.113." + (server.Id % 200).ToString(CultureInfo.InvariantCulture));
        server.Ips.Add("2001:db8::" + server.Id.ToString("x", CultureInfo.InvariantCulture));
        Servers.Add(server);
        return server;
    }

    /// <summary>
    /// Adds a task.
    /// </summary>
    /// <param name="vpsId">The server.</param>
    /// <param name="action">The action name.</param>
    /// <param name="status">The state.</param>
    /// <returns>The task.</returns>
    public FakeTask AddTask(int vpsId, string action, int status)
    {
        var task = new FakeTask(_nextTask++, vpsId, action, status);
        Tasks.Add(task);
        return task;
    }

    /// <summary>
    /// Finds a server by hostname.
    /// </summary>
    /// <param name="hostname">The hostname.</param>
    /// <returns>The server, or <see langword="null"/>.</returns>
    public FakeServer? Find(string hostname)
    {
        return Servers.SingleOrDefault(server => server.Hostname == hostname);
    }

    /// <summary>
    /// Counts the requests of one call.
    /// </summary>
    /// <param name="act">The <c>act</c>.</param>
    /// <param name="argument">An argument the request must carry, or <see langword="null"/>.</param>
    /// <returns>The count.</returns>
    public int Count(string act, string? argument = null)
    {
        return Requests.Count(request => request.Act == act && (argument is null || request.Query.ContainsKey(argument)));
    }

    /// <summary>
    /// Counts the power actions of one kind.
    /// </summary>
    /// <param name="action">The action word.</param>
    /// <returns>The count.</returns>
    public int CountAction(string action)
    {
        return Requests.Count(
            request => request.Act == "vs" && request.Query.TryGetValue("action", out var word) && word == action);
    }

    /// <summary>
    /// Builds a JSON answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="value">The body.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Json(HttpStatusCode status, object value)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json"),
        };
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("A request without an address.");
        var query = Decode(uri.Query.TrimStart('?'));
        var form = request.Content is null
            ? new Dictionary<string, string>()
            : Decode(await request.Content.ReadAsStringAsync(cancellationToken));
        var recorded = new RecordedRequest(request.Method, uri.Scheme, uri.Host, uri.Port, uri.AbsolutePath, query, form);
        Requests.Add(recorded);

        if (Unreachable)
        {
            throw new HttpRequestException("Connection refused (" + uri + ")");
        }

        if (ForcedStatus is { } status)
        {
            var forced = new HttpResponseMessage(status) { RequestMessage = request };
            forced.Headers.Location = new Uri("https://elsewhere.example.test/index.php");
            forced.Content = new StringContent(ForcedBody ?? string.Empty);
            return forced;
        }

        if (ForcedBody is { } body)
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body), RequestMessage = request };
        }

        var answer = IsSigned(query) ? Answer(recorded) : Error("Invalid API credentials");
        answer.RequestMessage = request;
        return answer;
    }

    /// <summary>
    /// Builds the refusal frame of the documentation: HTTP 200 and an <c>error</c> map.
    /// </summary>
    /// <param name="text">The message.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Error(string text)
    {
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?> { ["title"] = "Virtualizor", ["error"] = new Dictionary<string, string> { ["1"] = text } });
    }

    /// <summary>
    /// Builds a successful write frame.
    /// </summary>
    /// <param name="extra">Members to add.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Done(Dictionary<string, object?>? extra = null)
    {
        var body = new Dictionary<string, object?> { ["title"] = "Virtualizor", ["done"] = 1 };
        foreach (var pair in extra ?? new Dictionary<string, object?>())
        {
            body[pair.Key] = pair.Value;
        }

        return Json(HttpStatusCode.OK, body);
    }

    /// <summary>
    /// Decodes a query or a form.
    /// </summary>
    /// <param name="text">The encoded text.</param>
    /// <returns>The names and values.</returns>
    private static Dictionary<string, string> Decode(string text)
    {
        var parsed = HttpUtility.ParseQueryString(text);
        return parsed.AllKeys.OfType<string>().ToDictionary(key => key, key => parsed[key] ?? string.Empty);
    }

    /// <summary>
    /// Writes a number as text, as the documented samples do.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The text.</returns>
    private static string Text(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Checks the credentials and the signature of a request.
    /// </summary>
    /// <param name="query">The query arguments.</param>
    /// <returns><see langword="true"/> when the key, the password and the signature are right.</returns>
    private static bool IsSigned(Dictionary<string, string> query)
    {
        if (!query.TryGetValue("adminapikey", out var key)
            || !query.TryGetValue("adminapipass", out var password)
            || !query.TryGetValue("apikey", out var signature)
            || key != Key
            || password != Password
            || signature.Length != 40
            || query.GetValueOrDefault("api") != "json")
        {
            return false;
        }

        var salt = signature[..8];
        var digest = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(Password + salt))).ToLowerInvariant();
        return signature == salt + digest;
    }

    /// <summary>
    /// Answers a signed request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Answer(RecordedRequest request)
    {
        var query = request.Query;
        return request.Act switch
        {
            "vs" when query.TryGetValue("vs_status", out var ids) => Status(ids),
            "vs" when query.TryGetValue("action", out var action) => Power(action, query),
            "vs" when query.TryGetValue("suspend", out var id) => Suspend(id, true),
            "vs" when query.TryGetValue("unsuspend", out var id) => Suspend(id, false),
            "vs" when query.TryGetValue("delete", out var id) => Delete(id),
            "vs" when RefuseListingAfterCreate && Count("addvs") > 0 => Error("Listing unavailable"),
            "vs" => List(query),
            "managevps" => Manage(query),
            "addvs" => Create(request.Form),
            "rebuild" => Rebuild(request.Form),
            "editvs" => Edit(query, request.Form),
            "plans" => ListPlans(query),
            "ostemplates" => Templates(),
            "vsbandwidth" => Bandwidth(query),
            "vnc" => Vnc(query),
            "tasks" => ListTasks(query),
            _ => Error("Unknown action"),
        };
    }

    /// <summary>
    /// Finds a server by its id text.
    /// </summary>
    /// <param name="id">The id text.</param>
    /// <returns>The server, or <see langword="null"/>.</returns>
    private FakeServer? ById(string? id)
    {
        return Servers.SingleOrDefault(server => Text(server.Id) == id);
    }

    /// <summary>
    /// Answers <c>act=vs&amp;vs_status</c>: <c>1</c> running, <c>0</c> stopped, no entry for an unknown id.
    /// </summary>
    /// <param name="ids">The ids, comma separated.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Status(string ids)
    {
        var map = new Dictionary<string, string>();
        foreach (var server in ids.Split(',').Select(ById).OfType<FakeServer>())
        {
            map[Text(server.Id)] = server.Running ? "1" : "0";
        }

        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["status"] = map });
    }

    /// <summary>
    /// Answers a power action.
    /// </summary>
    /// <param name="action">The action word.</param>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Power(string action, IReadOnlyDictionary<string, string> query)
    {
        if (ById(query.GetValueOrDefault("vpsid")) is not { } server || server.Suspended)
        {
            return Error("The VPS could not be found or is suspended");
        }

        switch (action)
        {
            case "start":
                server.Running = !IgnorePowerChanges || server.Running;
                break;
            case "stop":
            case "poweroff":
                server.Running = IgnorePowerChanges && server.Running;
                break;
            case "restart":
                break;
            default:
                return Error("Unknown power action");
        }

        return Done();
    }

    /// <summary>
    /// Answers a suspension or its lifting.
    /// </summary>
    /// <param name="id">The id text.</param>
    /// <param name="suspend">Whether to suspend.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Suspend(string id, bool suspend)
    {
        if (ById(id) is not { } server)
        {
            return Error("The VPS could not be found");
        }

        server.Suspended = suspend;
        if (suspend)
        {
            server.Running = false;
        }

        return Done();
    }

    /// <summary>
    /// Answers a delete.
    /// </summary>
    /// <param name="id">The id text.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Delete(string id)
    {
        if (ById(id) is not { } server)
        {
            return Error("The VPS could not be found");
        }

        if (!KeepDeleted)
        {
            Servers.Remove(server);
        }

        return Done();
    }

    /// <summary>
    /// Answers the listing, one based, in the shape of the documented sample; an empty page is <c>[]</c>.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage List(IReadOnlyDictionary<string, string> query)
    {
        var page = int.Parse(query.GetValueOrDefault("page", "1"), CultureInfo.InvariantCulture);
        var size = int.Parse(query.GetValueOrDefault("reslen", "50"), CultureInfo.InvariantCulture);
        var rows = Servers.OrderBy(server => server.Id).Skip((page - 1) * size).Take(size).ToList();
        object vs = rows.Count == 0
            ? Array.Empty<object>()
            : rows.ToDictionary(
                server => Text(server.Id),
                server => (object)new Dictionary<string, string>
                {
                    ["vpsid"] = Text(server.Id),
                    ["hostname"] = server.Hostname,
                    ["ip"] = server.Ips.FirstOrDefault() ?? string.Empty,
                    ["ram"] = Text(server.Ram),
                    ["cores"] = Text(server.Cores),
                    ["space"] = Text(server.Space),
                    ["status"] = server.Running ? "1" : "0",
                    ["serid"] = Text(server.NodeId),
                    ["uid"] = Text(server.OwnerId),
                    ["virt"] = "kvm",
                });
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?> { ["title"] = "Virtualizor", ["vs"] = vs, ["vs_count"] = Text(Servers.Count) });
    }

    /// <summary>
    /// Answers <c>act=managevps</c> in the shape of the documented sample.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Manage(IReadOnlyDictionary<string, string> query)
    {
        if (ById(query.GetValueOrDefault("vpsid")) is not { } server)
        {
            return Error("The VPS could not be found");
        }

        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["title"] = "Virtualizor",
                ["vps"] = new Dictionary<string, object?>
                {
                    ["vpsid"] = Text(server.Id),
                    ["hostname"] = server.Hostname,
                    ["ram"] = Text(server.Ram),
                    ["cores"] = Text(server.Cores),
                    ["space"] = Text(server.Space),
                    ["status"] = server.Running ? "1" : "0",
                    ["virt"] = "kvm",
                    ["serid"] = Text(server.NodeId),
                    ["uid"] = Text(server.OwnerId),
                    ["ips"] = server.Ips.ToArray(),
                },
            });
    }

    /// <summary>
    /// Answers <c>act=addvs</c>.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="HttpRequestException">The connection drops after the create, when told to.</exception>
    private HttpResponseMessage Create(IReadOnlyDictionary<string, string> form)
    {
        if (RefuseCreate
            || form.GetValueOrDefault("addvps") != "1"
            || Plans.All(plan => Text(plan.Id) != form.GetValueOrDefault("plid"))
            || (Text(OsId) != form.GetValueOrDefault("osid") && form.GetValueOrDefault("osid") != "1092"))
        {
            return Error(RefusalText + " " + form.GetValueOrDefault("hostname"));
        }

        var server = AddServer(
            form.GetValueOrDefault("hostname", string.Empty),
            true,
            int.Parse(form.GetValueOrDefault("uid", "0"), CultureInfo.InvariantCulture));
        server.NodeId = int.Parse(form.GetValueOrDefault("serid", "0"), CultureInfo.InvariantCulture);
        server.RootPassword = form.GetValueOrDefault("rootpass", string.Empty);
        if (DropCreateAnswer)
        {
            throw new HttpRequestException("The connection was reset.");
        }

        return Done(
            new Dictionary<string, object?>
            {
                ["vs_info"] = new Dictionary<string, object?>
                {
                    ["vpsid"] = Text(server.Id),
                    ["hostname"] = server.Hostname,
                    ["ips"] = server.Ips.Take(1).ToArray(),
                },
            });
    }

    /// <summary>
    /// Answers <c>act=rebuild</c> as the documented sample does: <c>done</c> and the task id.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="HttpRequestException">The connection drops after the rebuild was queued, when told to.</exception>
    private HttpResponseMessage Rebuild(IReadOnlyDictionary<string, string> form)
    {
        if (form.GetValueOrDefault("reos") != "1"
            || ById(form.GetValueOrDefault("vpsid")) is not { } server
            || form.GetValueOrDefault("newpass") != form.GetValueOrDefault("conf"))
        {
            return Error("The rebuild could not be started");
        }

        server.OsId = int.Parse(form.GetValueOrDefault("osid", "0"), CultureInfo.InvariantCulture);
        server.RootPassword = form.GetValueOrDefault("newpass", string.Empty);
        var task = AddTask(server.Id, "rebuildvs", RebuildTaskStatus);
        if (DropRebuildAnswer)
        {
            throw new HttpRequestException("The connection was reset.");
        }

        return Done(new Dictionary<string, object?> { ["actid"] = Text(task.Id) });
    }

    /// <summary>
    /// Answers <c>act=editvs</c>: only the fields sent change.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="form">The form.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Edit(IReadOnlyDictionary<string, string> query, IReadOnlyDictionary<string, string> form)
    {
        if (ById(query.GetValueOrDefault("vpsid")) is not { } server || form.GetValueOrDefault("editvps") != "1")
        {
            return Error("The VPS could not be edited");
        }

        if (form.TryGetValue("ram", out var ram))
        {
            server.Ram = long.Parse(ram, CultureInfo.InvariantCulture);
        }

        if (form.TryGetValue("space", out var space))
        {
            server.Space = long.Parse(space, CultureInfo.InvariantCulture);
        }

        if (form.TryGetValue("cores", out var cores))
        {
            server.Cores = int.Parse(cores, CultureInfo.InvariantCulture);
        }

        return Done();
    }

    /// <summary>
    /// Answers <c>act=plans</c> in the shape of the documented sample, zero based.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ListPlans(IReadOnlyDictionary<string, string> query)
    {
        var page = int.Parse(query.GetValueOrDefault("page", "0"), CultureInfo.InvariantCulture);
        var size = int.Parse(query.GetValueOrDefault("reslen", "50"), CultureInfo.InvariantCulture);
        var rows = Plans.Skip(page * size).Take(size).ToDictionary(
            plan => Text(plan.Id),
            plan => new Dictionary<string, string>
            {
                ["plid"] = Text(plan.Id),
                ["plan_name"] = plan.Name,
                ["virt"] = "kvm",
                ["ram"] = Text(plan.Ram),
                ["space"] = Text(plan.Space),
                ["cores"] = Text(plan.Cores),
            });
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["plans"] = rows });
    }

    /// <summary>
    /// Answers <c>act=ostemplates</c> with the two templates of the documented sample.
    /// </summary>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Templates()
    {
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["ostemplates"] = new Dictionary<string, object?>
                {
                    ["1092"] = new Dictionary<string, string>
                    {
                        ["osid"] = "1092",
                        ["name"] = "almalinux-9.3-x86_64",
                        ["filename"] = "almalinux-9.3-x86_64.tar.gz",
                        ["type"] = "lxc",
                        ["distro"] = "almalinux",
                        ["size"] = "184549376",
                        ["Nvirt"] = "lxc",
                    },
                    ["1093"] = new Dictionary<string, string>
                    {
                        ["osid"] = "1093",
                        ["name"] = "ubuntu-22.04-x86_64",
                        ["filename"] = "ubuntu-22.04-x86_64.img",
                        ["type"] = "kvm",
                        ["distro"] = "ubuntu",
                        ["size"] = "2147483648",
                        ["Nvirt"] = "kvm",
                    },
                },
                ["installed"] = new Dictionary<string, int> { ["1092"] = 3, ["1093"] = 5 },
            });
    }

    /// <summary>
    /// Answers <c>act=vsbandwidth</c> in the shape of the documented sample: numbers as numbers, in megabytes.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Bandwidth(IReadOnlyDictionary<string, string> query)
    {
        var usage = new Dictionary<string, object?>();
        foreach (var server in query.GetValueOrDefault("vm_ids", string.Empty).Split(',').Select(ById).OfType<FakeServer>())
        {
            usage[Text(server.Id)] = new Dictionary<string, object?>
            {
                ["used"] = server.BandwidthUsedMb,
                ["used_gb"] = (server.BandwidthUsedMb / 1024.0).ToString("F2", CultureInfo.InvariantCulture),
                ["limit"] = server.BandwidthLimitMb,
                ["limit_gb"] = server.BandwidthLimitMb / 1024,
            };
        }

        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?> { ["title"] = "VPS Bandwidth Utilization", ["vpsusage"] = usage });
    }

    /// <summary>
    /// Answers <c>act=vnc&amp;novnc=</c> in the shape of the documented sample: the details are in <c>info</c> and the port
    /// is written as text. A server with VNC off, or an unknown one, is answered with a refusal.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Vnc(IReadOnlyDictionary<string, string> query)
    {
        if (ById(query.GetValueOrDefault("novnc")) is not { VncEnabled: true } server)
        {
            return Error("VNC is not available for this VPS");
        }

        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["title"] = "Virtualizor",
                ["info"] = new Dictionary<string, object?>
                {
                    ["vnc_hostname"] = server.VncHost,
                    ["port"] = Text(server.VncPort),
                    ["virt"] = "kvm",
                    ["password"] = server.VncPassword,
                },
            });
    }

    /// <summary>
    /// Answers <c>act=tasks</c>;<c>tasks</c> is <c>null</c> when no task matches, as documented.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ListTasks(IReadOnlyDictionary<string, string> query)
    {
        var rows = Tasks
            .Where(task => !query.TryGetValue("vpsid", out var vps) || Text(task.VpsId) == vps)
            .Where(task => !query.TryGetValue("action", out var action) || task.Action == action)
            .Where(task => !query.TryGetValue("status", out var status) || Text(task.Status) == status)
            .OrderByDescending(task => task.Id)
            .Take(int.Parse(query.GetValueOrDefault("reslen", "50"), CultureInfo.InvariantCulture))
            .ToDictionary(
                task => Text(task.Id),
                task => new Dictionary<string, string>
                {
                    ["actid"] = Text(task.Id),
                    ["vpsid"] = Text(task.VpsId),
                    ["action"] = task.Action,
                    // The documented sample shows a completed row with status 1; the plugin must not read it.
                    ["status"] = "1",
                    ["status_txt"] = "Completed",
                    ["progress"] = "100",
                });
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?> { ["title"] = "Tasks List", ["tasks"] = rows.Count == 0 ? null : rows });
    }
}
