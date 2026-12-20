using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Web;
using LouisAgent.Testing.Packs;

namespace LouisAgent.Core.Mcp.Tests;

/// <summary>
/// The servers are toolsets like any other: each under its own name, its tools named from the settings before any
/// server was asked, and on or off by what its last list said.
/// </summary>
public class McpServersPackTests
{
    /// <summary>What a toolset's tools are made from; a server's need none of it.</summary>
    private static readonly IPackContext Context =
        new ToolsetContext(TestPaths.Agent(), new NoWebAccess(new WebLimits()), new EngineLimits());

    /// <summary>Two servers, the first with a guide.</summary>
    private static readonly McpServersOptions Two = new()
    {
        Servers = new Dictionary<string, McpServerOptions>
        {
            ["barn"] = new()
            {
                Tools = ["feed"],
                Skill = "feeding",
            },
            ["gate"] = new() { Tools = ["look", "turn"] },
        },
    };

    /// <summary>Each server is a toolset, its tools' names and its guide known from the settings.</summary>
    [Test]
    public void EachServer_IsAToolset_KnownBeforeItAnswers()
    {
        var pack = new McpServersPack(Two);

        Assert.That(pack.Toolsets.Select(toolset => toolset.Name), Is.EqualTo(new[] { "barn", "gate" }));
        Assert.Multiple(() =>
        {
            Assert.That(pack.Toolsets[0].ToolNames, Is.EqualTo(new[] { "barn_feed" }));
            Assert.That(pack.Toolsets[0].Skill, Is.EqualTo("feeding"));
            Assert.That(pack.Toolsets[1].ToolNames, Is.EqualTo(new[] { "gate_look", "gate_turn" }));
            Assert.That(pack.Toolsets[1].Skill, Is.Null);
            Assert.That(PackConvertibility.Problems(pack, []), Is.Empty);
        });
    }

    /// <summary>
    /// A server that reads links has one more tool, its reader, known by name before any server answers; one that
    /// doesn't has only the tools the settings name.
    /// </summary>
    [Test]
    public void AServerThatReadsLinks_KnowsItsReader_BeforeItAnswers()
    {
        var settings = new McpServersOptions
        {
            Servers = new Dictionary<string, McpServerOptions>
            {
                ["gate"] = new()
                {
                    Tools = ["look", "turn"],
                    ReadsLinks = true
                },
                ["barn"] = new() { Tools = ["feed"] },
            },
        };

        var pack = new McpServersPack(settings);

        Assert.Multiple(() =>
        {
            Assert.That(pack.Toolsets[0].ToolNames, Is.EqualTo(new[] { "gate_look", "gate_turn", "gate_read_link" }));
            Assert.That(pack.Toolsets[1].ToolNames, Is.EqualTo(new[] { "barn_feed" }));
            Assert.That(PackConvertibility.Problems(pack, []), Is.Empty);
        });
    }

    /// <summary>Nobody vouches that a server's calls can run at once, so an engine never runs them so.</summary>
    [Test]
    public void AServersCalls_AreNeverRunSideBySide()
    {
        var pack = new McpServersPack(Two);

        Assert.That(pack.Toolsets.Select(toolset => toolset.ParallelSafe), Is.EqualTo(new[] { false, false }));
    }

    /// <summary>
    /// A host builds its first engine before it starts, so a server nobody asked yet is off and says why.
    /// </summary>
    [Test]
    public void BeforeTheHostStarts_EveryServerIsOff_AndSaysWhy()
    {
        var pack = new McpServersPack(Two);

        Assert.That(pack.Toolsets.Select(toolset => toolset.Reason?.Invoke(Context)?.Words),
            Is.EqualTo(new[] { WordsOfNoAnswer("barn"), WordsOfNoAnswer("gate") }));
        Assert.That(pack.Toolsets.Any(toolset => toolset.IsAvailable(Context)), Is.False);
    }

    /// <summary>
    /// Once the host asks its servers, a toolset says what the server's slot says and hands over the slot's tools,
    /// which a refusal that comes just after the question doesn't take away.
    /// </summary>
    [Test]
    public async Task OnceServed_AToolset_IsWhatItsSlotSays()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        var settings = new McpServersOptions { Servers = new() { ["gate"] = gate.Settings } };
        var pack = new McpServersPack(settings);
        pack.Serve(new Dictionary<string, ServerSlot> { ["gate"] = gate.Slot });

        gate.Take(TestSlot.RightList);
        Assert.That(pack.Toolsets.Select(toolset => toolset.IsAvailable(Context)), Is.EqualTo(new[] { true }));
        gate.Take(TestSlot.OtherList);
        IReadOnlyList<object> made = pack.Toolsets[0].CreateTools(Context);

        Assert.Multiple(() =>
        {
            Assert.That(made, Is.EqualTo(gate.Slot.Tools).And.Count.EqualTo(2));
            Assert.That(pack.Toolsets[0].IsAvailable(Context), Is.False);
            Assert.That(pack.Toolsets[0].Reason?.Invoke(Context)?.Words, Is.EqualTo(gate.Words));
        });
    }

    /// <summary>What is said of a server that hasn't answered since the host started.</summary>
    private static string WordsOfNoAnswer(string server) => new ServerState.NotAnswered(server).Reason.Words;
}
