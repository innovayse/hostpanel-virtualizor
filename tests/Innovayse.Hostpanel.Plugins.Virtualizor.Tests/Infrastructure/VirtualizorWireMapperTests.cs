using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Tests.Infrastructure;

/// <summary>
/// The reading of answer bodies copied from the samples of the vendor's Admin API documentation, unchanged except for
/// white space.
/// </summary>
public sealed class VirtualizorWireMapperTests
{
    /// <summary>
    /// The sample of "List Virtual Servers".
    /// </summary>
    private const string ListSample = """
        {"title":"Virtualizor","vs":{"1":{"vpsid":"1","hostname":"web01.example.com","ip":"203.0.113.10","ram":"1024","cores":"2","space":"20","status":"1","serid":"0","uid":"3","virt":"kvm"}},"vs_count":"1"}
        """;

    /// <summary>
    /// The sample of "Manage VPS".
    /// </summary>
    private const string ManageSample = """
        {"title":"Virtualizor","vps":{"vpsid":"7","hostname":"web01.example.com","ram":"1024","cores":"2","space":"20","status":"1","virt":"kvm","serid":"1","uid":"3","ips":["203.0.113.10"]}}
        """;

    /// <summary>
    /// The sample of "List Plans".
    /// </summary>
    private const string PlansSample = """
        {"plans":{"1":{"plid":"1","plan_name":"small_lxc","virt":"lxc","ram":"1024","space":"5","cores":"2"}}}
        """;

    /// <summary>
    /// The sample of "VPS Utilization API", where the figures are JSON numbers.
    /// </summary>
    private const string BandwidthSample = """
        {"title":"VPS Bandwidth Utilization","vpsusage":{"4":{"used":24576,"used_gb":"24.00","limit":512000,"limit_gb":500,"free":487424,"percent":4.8},"5":{"used":10240,"used_gb":"10.00","limit":0,"limit_gb":0,"free":0,"percent":0}}}
        """;

    /// <summary>
    /// The sample of "Get VPS Status".
    /// </summary>
    private const string StatusSample = """{ "status": { "7": "1", "8": "0", "9": "1" } }""";

    /// <summary>
    /// The documented answer of a task listing that matches nothing.
    /// </summary>
    private const string NoTasks = """{"title":"Tasks List","tasks":null}""";

    /// <summary>
    /// Parses a sample.
    /// </summary>
    /// <param name="json">The sample.</param>
    /// <returns>The root of the answer.</returns>
    private static System.Text.Json.JsonElement Root(string json)
    {
        var answer = VirtualizorAnswer.TryParse(json);
        Assert.NotNull(answer);
        Assert.False(answer.HasError);
        return answer.Root;
    }

    /// <summary>
    /// The listing sample reads as one server of user 3.
    /// </summary>
    [Fact]
    public void ListedServers_ReadTheDocumentedSample()
    {
        var server = Assert.Single(VirtualizorWireMapper.ListedServers(Root(ListSample)));

        Assert.Equal(1, server.Id);
        Assert.Equal("web01.example.com", server.Hostname);
        Assert.Equal(3, server.OwnerId);
        Assert.Equal("203.0.113.10", server.IpAddress);
    }

    /// <summary>
    /// The manage sample reads as server 7 on node 1 with its address and sizes.
    /// </summary>
    [Fact]
    public void Server_ReadsTheDocumentedSample()
    {
        var server = VirtualizorWireMapper.Server(Root(ManageSample), 7, VirtualizorPowerState.Running);

        Assert.NotNull(server);
        Assert.Equal(1, server.NodeId);
        Assert.Equal(3, server.OwnerId);
        Assert.Equal("203.0.113.10", server.IpAddress);
        Assert.Null(server.Ipv6Address);
        Assert.Equal(1024, server.RamMb);
        Assert.Equal(20, server.DiskGb);
        Assert.Null(VirtualizorWireMapper.Server(Root(ManageSample), 8, VirtualizorPowerState.Running));
    }

    /// <summary>
    /// The plan sample reads with its numbers written as text.
    /// </summary>
    [Fact]
    public void Plans_ReadTheDocumentedSample()
    {
        var plan = Assert.Single(VirtualizorWireMapper.Plans(Root(PlansSample)));

        Assert.Equal((1, "small_lxc", 2, 1024L, 5L), (plan.Id, plan.Name, plan.Cores ?? 0, plan.RamMb ?? 0, plan.SpaceGb ?? 0));
    }

    /// <summary>
    /// The utilization sample reads with its numbers written as numbers, and a server without a row is none.
    /// </summary>
    [Fact]
    public void Bandwidth_ReadsTheDocumentedSample()
    {
        var bandwidth = VirtualizorWireMapper.Bandwidth(Root(BandwidthSample), 4);

        Assert.NotNull(bandwidth);
        Assert.Equal(24576, bandwidth.UsedMb);
        Assert.Equal(512000, bandwidth.LimitMb);
        Assert.Null(VirtualizorWireMapper.Bandwidth(Root(BandwidthSample), 6));
    }

    /// <summary>
    /// The status sample reads <c>1</c> as running and <c>0</c> as stopped, and has no entry for another server.
    /// </summary>
    [Fact]
    public void Power_ReadsTheDocumentedSample()
    {
        var root = Root(StatusSample);

        Assert.Equal(VirtualizorPowerState.Running, VirtualizorWireMapper.Power(VirtualizorWireMapper.PowerWord(root, 7) ?? -1));
        Assert.Equal(VirtualizorPowerState.Stopped, VirtualizorWireMapper.Power(VirtualizorWireMapper.PowerWord(root, 8) ?? -1));
        Assert.Null(VirtualizorWireMapper.PowerWord(root, 10));
        Assert.Null(VirtualizorWireMapper.Power(2));
    }

    /// <summary>
    /// A task listing whose <c>tasks</c> is <c>null</c> has no task.
    /// </summary>
    [Fact]
    public void NewestTask_OfANullListing_IsZero()
    {
        Assert.Equal(0, VirtualizorWireMapper.NewestTask(Root(NoTasks)));
    }

    /// <summary>
    /// The documented refusal frame is an error; empty <c>error</c> members and a <c>done</c> of 0 are not.
    /// </summary>
    [Fact]
    public void Answer_ReadsTheDocumentedFrame()
    {
        Assert.True(VirtualizorAnswer.TryParse("""{"title":"Virtualizor","error":{"1":"message"}}""")?.HasError);
        Assert.False(VirtualizorAnswer.TryParse("""{"error":[]}""")?.HasError);
        Assert.False(VirtualizorAnswer.TryParse("""{"error":{}}""")?.HasError);
        Assert.True(VirtualizorAnswer.TryParse("""{"title":"Virtualizor","done":1,"actid":"12345"}""")?.IsDone);
        Assert.False(VirtualizorAnswer.TryParse("""{"done":0}""")?.IsDone);
        Assert.Null(VirtualizorAnswer.TryParse("not json"));
        Assert.Null(VirtualizorAnswer.TryParse("[1,2]"));
    }

    /// <summary>
    /// A number is read from a number or from plain digits only.
    /// </summary>
    [Fact]
    public void Id_ReadsDigitsOnly()
    {
        var root = Root("""{"a":"7","b":7,"c":"7.5","d":" 7","e":"0x7","f":"-7"}""");

        Assert.Equal(7, VirtualizorWireMapper.Id(root, "a"));
        Assert.Equal(7, VirtualizorWireMapper.Id(root, "b"));
        Assert.Null(VirtualizorWireMapper.Id(root, "c"));
        Assert.Null(VirtualizorWireMapper.Id(root, "d"));
        Assert.Null(VirtualizorWireMapper.Id(root, "e"));
        Assert.Null(VirtualizorWireMapper.Id(root, "f"));
    }
}
