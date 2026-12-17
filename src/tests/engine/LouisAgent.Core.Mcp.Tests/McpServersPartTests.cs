using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Mcp.Tests.Hosting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests;

/// <summary>
/// <c>AddMcpServers()</c> takes the servers from the host's settings, and refuses what can't be right while the host
/// is being composed, before anything starts.
/// </summary>
public class McpServersPartTests
{
    /// <summary>Settings that can't be right stop the program, naming every key at once and no address.</summary>
    [Test]
    public void SettingsThatAreWrong_StopTheHostAsItIsComposed_NamingEveryKey()
    {
        LouisAgentBuilder agent = BuilderWith(new Dictionary<string, string?>
        {
            ["McpServers:Servers:gate:Address"] = "http://example.com/mcp",
            ["McpServers:Servers:gate:Tools:0"] = "look",
            ["McpServers:Servers:barn:Address"] = "http://127.0.0.1:5100/mcp",
            ["McpServers:Limits:AskAgainEvery"] = "00:00:00",
        });

        Assert.That(() => agent.AddMcpServers(), Throws.TypeOf<OptionsValidationException>()
            .With.Message.Contains("McpServers:Servers:gate:Address is plain http")
            .And.Message.Contains("McpServers:Servers:barn:Tools names no tool")
            .And.Message.Contains("McpServers:Limits:AskAgainEvery is 00:00:00")
            .And.Message.Not.Contains("example.com"));
    }

    /// <summary>Both sections are bound as every part's are, so a program's settings file is held to them.</summary>
    [Test]
    public void BothSections_AreBoundOnce_ForTheProgramsSettingsFile()
    {
        LouisAgentBuilder agent = BuilderWith([]);

        agent.AddMcpServers();

        Assert.That(Sections.BoundIn(agent.Services).Select(section => section.Section),
            Is.EquivalentTo(new[] { "McpServers", "McpServers:Limits" }));
    }

    /// <summary>Added once, like every pack: a second time stops the program, naming the pack.</summary>
    [Test]
    public void AddedASecondTime_TheHostIsRefused()
    {
        LouisAgentBuilder agent = BuilderWith([]).AddMcpServers();

        Assert.That(() => agent.AddMcpServers(), Throws.TypeOf<AgentCatalogException>()
            .With.Message.Contains("'McpServersPack' was added twice"));
    }

    /// <summary>A server under the name of another toolset stops the program, naming that name.</summary>
    [Test]
    public void AServerUnderATakenName_StopsTheHost_NamingIt()
    {
        LouisAgentBuilder agent = BuilderWith(TheGate()).AddPack(new FakePack("gate")).AddMcpServers();

        Assert.That(() => agent.BuildCatalog(), Throws.TypeOf<AgentCatalogException>()
            .With.Message.Contains("'gate' is registered twice as a toolset"));
    }

    /// <summary>
    /// A server's tool whose name another pack has stops the program, naming the tool, the server and the other.
    /// </summary>
    [Test]
    public void AToolUnderATakenName_StopsTheHost_NamingBothToolsets()
    {
        PackToolset other = new("other", "Has the name already", Skill: null, _ => [], _ => [],
            ToolNames: ["gate_look"]);
        LouisAgentBuilder agent = BuilderWith(TheGate()).AddPack(new FakePack(toolsets: [other])).AddMcpServers();

        Assert.That(() => agent.BuildCatalog(), Throws.TypeOf<AgentCatalogException>()
            .With.Message.Contains("'gate_look' is in two toolsets").And.Message.Contains("'gate'")
            .And.Message.Contains("'other'"));
    }

    /// <summary>The servers' tools keep to the host's own limits of a turn, the ones its engines have.</summary>
    [Test]
    public async Task AServersTools_KeepToTheHostsLimitsOfATurn()
    {
        await using MadeUpServer gate = await MadeUpServer.StartAsync();
        gate.Answers = (_, _) => Task.FromResult(new CallToolResult
        {
            IsError = true,
            Content = [new TextContentBlock { Text = new string('q', 500) }],
        });
        var servers = new Dictionary<string, McpServerOptions> { ["gate"] = gate.Accept() };
        await using ServersHost host = ServersHost.Compose(servers, agent =>
            ((IConfigurationManager)agent.Configuration)["Limits:Turns:ToolResultCharacters"] = "100");
        await host.Host.StartAsync();

        Assert.That(host.Slots["gate"].Tools, Has.Count.EqualTo(1));
        AIFunction look = host.Slots["gate"].Tools[0];
        Exception said = Assert.CatchAsync(async () => await look.InvokeAsync())!;

        Assert.That(said.Message.Count(letter => letter == 'q'), Is.InRange(1, 100));
    }

    /// <summary>The settings of one server that can be right.</summary>
    private static Dictionary<string, string?> TheGate() => new()
    {
        ["McpServers:Servers:gate:Address"] = "http://127.0.0.1:5100/mcp",
        ["McpServers:Servers:gate:Tools:0"] = "look",
    };

    /// <summary>A host's builder over these settings alone.</summary>
    private static LouisAgentBuilder BuilderWith(Dictionary<string, string?> settings) =>
        new(new ServiceCollection(), new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
}
