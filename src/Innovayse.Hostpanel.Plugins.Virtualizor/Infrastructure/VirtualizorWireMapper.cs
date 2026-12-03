using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

/// <summary>
/// Reads the members of the panel's answers into Domain types. The documentation writes one number as a JSON number in
/// one sample and as text in another (<c>"vpsid": "1"</c> next to <c>"vpsid": 4</c>), and keys its lists by id, so a
/// number is read from either form, but only from plain decimal digits, and a list from an object or an array. A row
/// that lacks a member the plugin needs is left out rather than guessed.
/// </summary>
internal static class VirtualizorWireMapper
{
    /// <summary>
    /// Enumerates the rows of a list member, whether the panel wrote it as an object keyed by id or as an array. A
    /// missing or null member is an empty list.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The rows with their keys; the key of an array row is its index.</returns>
    public static IEnumerable<KeyValuePair<string, JsonElement>> Rows(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var list))
        {
            return [];
        }

        return list.ValueKind switch
        {
            JsonValueKind.Object => list.EnumerateObject().Select(member => KeyValuePair.Create(member.Name, member.Value)),
            JsonValueKind.Array => list.EnumerateArray()
                .Select((row, index) => KeyValuePair.Create(index.ToString(CultureInfo.InvariantCulture), row)),
            _ => [],
        };
    }

    /// <summary>
    /// Reads a whole number member written as a number or as decimal text.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The number, or <see langword="null"/> when the member is missing or is not a whole number.</returns>
    public static long? Long(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out var number) => number,
            JsonValueKind.String when value.GetString() is { } text && IsInteger(text) => long.Parse(
                text,
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture),
            _ => null,
        };
    }

    /// <summary>
    /// Reads a positive id member written as a number or as decimal text.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The id, or <see langword="null"/> when the member is missing or is not an id.</returns>
    public static int? Id(JsonElement parent, string name)
    {
        return Long(parent, name) is { } number and > 0 and <= int.MaxValue ? (int)number : null;
    }

    /// <summary>
    /// Reads a text member.
    /// </summary>
    /// <param name="parent">The object that holds the member.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or is not text.</returns>
    public static string? Text(JsonElement parent, string name)
    {
        return parent.ValueKind == JsonValueKind.Object
            && parent.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
    }

    /// <summary>
    /// Reads the power state of one server from the <c>status</c> map of <c>act=vs&amp;vs_status</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <returns>
    /// The state, or <see langword="null"/> when the map has no entry for the server. An entry that is neither
    /// <c>1</c> nor <c>0</c> is thrown by the caller, never taken for a state.
    /// </returns>
    public static long? PowerWord(JsonElement root, int id)
    {
        return root.TryGetProperty("status", out var map) ? Long(map, VirtualizorIds.Format(id)) : null;
    }

    /// <summary>
    /// Turns a power word into a state.
    /// </summary>
    /// <param name="word">The word, <c>1</c> or <c>0</c>.</param>
    /// <returns>The state, or <see langword="null"/> for any other value.</returns>
    public static VirtualizorPowerState? Power(long word)
    {
        return word switch
        {
            1 => VirtualizorPowerState.Running,
            0 => VirtualizorPowerState.Stopped,
            _ => null,
        };
    }

    /// <summary>
    /// Reads the <c>vps</c> member of <c>act=managevps</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <param name="id">The <c>vpsid</c> that was asked for.</param>
    /// <param name="power">The power state read before.</param>
    /// <returns>The server, or <see langword="null"/> when the member is missing or names another server.</returns>
    public static VirtualizorServer? Server(JsonElement root, int id, VirtualizorPowerState power)
    {
        if (!root.TryGetProperty("vps", out var vps)
            || Id(vps, "vpsid") != id
            || Id(vps, "uid") is not { } owner)
        {
            return null;
        }

        var addresses = Rows(vps, "ips")
            .Select(row => row.Value.ValueKind == JsonValueKind.String ? row.Value.GetString() : null)
            .OfType<string>()
            .ToList();
        return new VirtualizorServer(
            id,
            Text(vps, "hostname") ?? string.Empty,
            owner,
            (int)(Long(vps, "serid") is { } node and >= 0 and <= int.MaxValue ? node : 0),
            power,
            VirtualizorAddresses.FirstIpv4(addresses),
            VirtualizorAddresses.FirstIpv6(addresses),
            Long(vps, "ram"),
            Long(vps, "space"));
    }

    /// <summary>
    /// Reads the rows of <c>act=vs</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <returns>The rows that carry an id, an owner and a hostname.</returns>
    public static List<VirtualizorListedServer> ListedServers(JsonElement root)
    {
        var servers = new List<VirtualizorListedServer>();
        foreach (var row in Rows(root, "vs").Select(pair => pair.Value))
        {
            if (Id(row, "vpsid") is { } id && Id(row, "uid") is { } owner && Text(row, "hostname") is { } hostname)
            {
                servers.Add(new VirtualizorListedServer(id, hostname, owner, Text(row, "ip")));
            }
        }

        return servers;
    }

    /// <summary>
    /// Reads the rows of <c>act=plans</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <returns>The rows that carry a <c>plid</c>.</returns>
    public static List<VirtualizorPlan> Plans(JsonElement root)
    {
        var plans = new List<VirtualizorPlan>();
        foreach (var row in Rows(root, "plans").Select(pair => pair.Value))
        {
            if (Id(row, "plid") is { } id)
            {
                var cores = Long(row, "cores") is { } count and > 0 and <= int.MaxValue ? (int?)count : null;
                plans.Add(
                    new VirtualizorPlan(
                        id,
                        Text(row, "plan_name") ?? string.Empty,
                        cores,
                        Long(row, "ram"),
                        Long(row, "space")));
            }
        }

        return plans;
    }

    /// <summary>
    /// Reads the rows of <c>act=ostemplates</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <returns>Every template with an <c>osid</c> and a name, once each.</returns>
    public static List<VirtualServerImage> Images(JsonElement root)
    {
        var images = new Dictionary<int, VirtualServerImage>();
        foreach (var row in Rows(root, "ostemplates").Select(pair => pair.Value))
        {
            if (Id(row, "osid") is { } id && Text(row, "name") is { Length: > 0 } name)
            {
                images.TryAdd(id, new VirtualServerImage(VirtualizorIds.Format(id), name));
            }
        }

        return images.Values.ToList();
    }

    /// <summary>
    /// Reads the row of one server of <c>act=vsbandwidth</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <param name="id">The <c>vpsid</c>.</param>
    /// <returns>The traffic, or <see langword="null"/> when the answer has no usable row for the server.</returns>
    public static VirtualizorBandwidth? Bandwidth(JsonElement root, int id)
    {
        if (!root.TryGetProperty("vpsusage", out var usage)
            || usage.ValueKind != JsonValueKind.Object
            || !usage.TryGetProperty(VirtualizorIds.Format(id), out var row)
            || Long(row, "used") is not { } used
            || Long(row, "limit") is not { } limit
            || used < 0
            || limit < 0)
        {
            return null;
        }

        return new VirtualizorBandwidth(used, limit);
    }

    /// <summary>
    /// Reads the VNC details of <c>act=vnc</c> from its <c>info</c> member: <c>vnc_hostname</c>, <c>port</c> (written as
    /// text in the documented sample) and <c>password</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <returns>
    /// The details, or <see langword="null"/> when the answer has no <c>info</c>, no host, or a port outside 1 to 65535.
    /// An empty password is read as none.
    /// </returns>
    public static VirtualizorVnc? Vnc(JsonElement root)
    {
        if (!root.TryGetProperty("info", out var info)
            || Text(info, "vnc_hostname")?.Trim() is not { Length: > 0 } host
            || Long(info, "port") is not { } port
            || port is < 1 or > 65535)
        {
            return null;
        }

        var password = Text(info, "password");
        return new VirtualizorVnc(host, (int)port, string.IsNullOrEmpty(password) ? null : password);
    }

    /// <summary>
    /// Reads the highest task id of <c>act=tasks</c>.
    /// </summary>
    /// <param name="root">The answer; its <c>tasks</c> member is <c>null</c> when no task matches.</param>
    /// <returns>The highest <c>actid</c>, or 0 when there is none.</returns>
    public static long NewestTask(JsonElement root)
    {
        return Rows(root, "tasks")
            .Select(pair => Long(pair.Value, "actid") ?? 0)
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>
    /// Reads the id of a new server from the answer of <c>act=addvs</c>.
    /// </summary>
    /// <param name="root">The answer.</param>
    /// <returns>The <c>vpsid</c> of <c>vs_info</c>, or <see langword="null"/> when the answer has none.</returns>
    public static int? CreatedId(JsonElement root)
    {
        return root.TryGetProperty("vs_info", out var info) ? Id(info, "vpsid") : null;
    }

    /// <summary>
    /// Tells whether a text is a whole number in plain decimal digits with an optional minus sign.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> for such a number of at most 18 digits.</returns>
    private static bool IsInteger(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var digits = text[0] == '-' ? text[1..] : text;
        return digits.Length is > 0 and <= 18 && digits.All(char.IsAsciiDigit);
    }
}
