using LouisAgent.Choices;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Mcp.Tests.Hosting;
using LouisAgent.Core.Mcp.Tests.Servers;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp.Tests.Config;

/// <summary>
/// A server's guide is looked for as the host starts, among the prompts of the product's catalogue and core's own, and
/// one that isn't there stops the start before any server is asked.
/// </summary>
public class McpServerSkillChecksTests
{
    private MadeUpServer _gate = null!;
    private MadeUpServer _barn = null!;

    /// <summary>Starts two servers.</summary>
    [SetUp]
    public async Task StartTheServers()
    {
        _gate = await MadeUpServer.StartAsync();
        _barn = await MadeUpServer.StartAsync();
    }

    /// <summary>Stops them.</summary>
    [TearDown]
    public async Task StopTheServers()
    {
        await _gate.DisposeAsync();
        await _barn.DisposeAsync();
    }

    /// <summary>
    /// A guide that no prompt holds stops the start, naming the setting and the guide, and no server was asked first.
    /// </summary>
    [Test]
    public async Task AGuideThatIsntThere_StopsTheStart_NamingItsKey()
    {
        await using ServersHost host = ServersHost.Compose(Servers(_gate, "watching"));

        Assert.That(async () => await host.Host.StartAsync(), Throws.TypeOf<OptionsValidationException>()
            .With.Message.Contains("McpServers:Servers:gate:Skill").And.Message.Contains("watching"));
        Assert.That(_gate.Requests, Is.Empty, "the check comes before any server is asked");
    }

    /// <summary>Every guide that isn't there is named at once.</summary>
    [Test]
    public async Task EveryGuideThatIsntThere_IsNamedAtOnce()
    {
        await using ServersHost host = ServersHost.Compose(BothServers());

        Assert.That(async () => await host.Host.StartAsync(), Throws.TypeOf<OptionsValidationException>()
            .With.Message.Contains("McpServers:Servers:gate:Skill")
            .And.Message.Contains("McpServers:Servers:barn:Skill"));
    }

    /// <summary>The server whose guide is there isn't named beside the one whose guide isn't.</summary>
    [Test]
    public async Task AGuideThatIsThere_IsNotNamed_BesideOneThatIsnt()
    {
        await using ServersHost host = ServersHost.Compose(BothServers(), agent => agent.AddPack(Guide("watching")));

        Assert.That(async () => await host.Host.StartAsync(), Throws.TypeOf<OptionsValidationException>()
            .With.Message.Contains("McpServers:Servers:barn:Skill")
            .And.Message.Not.Contains("McpServers:Servers:gate:Skill"));
    }

    /// <summary>A guide among a product's prompts starts the host.</summary>
    [Test]
    public async Task AGuideAmongAProductsPrompts_StartsTheHost()
    {
        await using ServersHost host = ServersHost.Compose(Servers(_gate, "watching"),
            agent => agent.AddPack(Guide("watching")));

        Assert.That(async () => await host.Host.StartAsync(), Throws.Nothing);
    }

    /// <summary>A guide among core's own files starts the host.</summary>
    [Test]
    public async Task AGuideAmongCoresOwnPrompts_StartsTheHost()
    {
        await using ServersHost host = ServersHost.Compose(Servers(_gate, CoreToolset.Skills.Wire()));

        Assert.That(async () => await host.Host.StartAsync(), Throws.Nothing);
    }

    /// <summary>A server that names no guide has nothing to check.</summary>
    [Test]
    public async Task ANamedServerWithNoGuide_StartsTheHost()
    {
        await using ServersHost host = ServersHost.Compose(Servers(_gate, skill: null));

        Assert.That(async () => await host.Host.StartAsync(), Throws.Nothing);
    }

    /// <summary>The settings of the server called <c>gate</c>, naming this guide.</summary>
    private static Dictionary<string, McpServerOptions> Servers(MadeUpServer server, string? skill)
    {
        McpServerOptions settings = server.Accept();
        settings.Skill = skill;
        return new Dictionary<string, McpServerOptions> { ["gate"] = settings };
    }

    /// <summary>Both servers, the gate naming the guide <c>watching</c> and the barn <c>listening</c>.</summary>
    private Dictionary<string, McpServerOptions> BothServers()
    {
        Dictionary<string, McpServerOptions> servers = Servers(_gate, "watching");
        McpServerOptions barn = _barn.Accept();
        barn.Skill = "listening";
        servers["barn"] = barn;
        return servers;
    }

    /// <summary>A product's pack with no tools, whose prompts hold the guide of this name.</summary>
    private static FakePack Guide(string name) => new(name, toolsets: []);
}
