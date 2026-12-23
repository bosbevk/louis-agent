using LouisAgent.Choices;
using LouisAgent.Core.Agent.Toolsets;

namespace LouisAgent.Cli.Tests.Hosting;

/// <summary>
/// The program, not the model, decides which tools exist in its chat: only the toolsets it names, and the clock. One
/// that can't be used stops the program before anything reaches a model.
/// </summary>
[NonParallelizable]
public class NamedToolsetsTests
{
    /// <summary>The clock's tool, which every chat has.</summary>
    private const string Clock = "GetToday";

    /// <summary>The toolset these programs name.</summary>
    private static readonly string Web = TestToolset.Web.Wire();

    /// <summary>A toolset these hosts know and can't use, since they are told of no agent to ask.</summary>
    private static readonly string Agents = CoreToolset.Agents.Wire();

    /// <summary>The names that stop a program, each with how its reason starts.</summary>
    private static readonly object[] Unusable =
    [
        new object[] { Agents, $"Toolset '{Agents}' needs Agent:AgentPeers to be set" },
        new object[] { "sums", "Unknown toolset(s): sums." },
        new object[] { "sums?", "Unknown toolset(s): sums?." }
    ];

    /// <summary>All a chat on that one toolset may offer.</summary>
    private static readonly string[] WebAndTheClock =
        [Clock, nameof(FakeWebTools.FetchUrl), nameof(FakeWebTools.ReadRenderedPage)];

    /// <summary>
    /// With one toolset named, that is all the model is sent, with the clock: no skills to make or run, and no tool
    /// that runs a script, though the program's catalogue holds them.
    /// </summary>
    [Test]
    public async Task OneToolsetNamed_IsAllTheModelIsOffered()
    {
        var program = new TerminalProgram("hello", "exit");

        await program.RunAsync(host => host.RunCliAsync([], [Web]));

        Assert.That(program.Model.ToolNamesSent.Single(), Is.EquivalentTo(WebAndTheClock));
    }

    /// <summary>A single question is answered on the toolsets named too.</summary>
    [Test]
    public async Task ASingleQuestion_IsAnsweredOnTheToolsetsNamed()
    {
        var program = new TerminalProgram();

        await program.RunAsync(host => host.RunCliAsync(["hello"], [Web]));

        Assert.That(program.Model.ToolNamesSent.Single(), Is.EquivalentTo(WebAndTheClock));
    }

    /// <summary>A program that names an empty list gets no toolset, never every one.</summary>
    [Test]
    public async Task AnEmptyList_IsNoToolset_NeverEveryOne()
    {
        var program = new TerminalProgram("hello", "exit");

        await program.RunAsync(host => host.RunCliAsync([], []));

        Assert.That(program.Model.ToolNamesSent.Single(), Is.EqualTo(new[] { Clock }));
    }

    /// <summary>
    /// A toolset this host can't use, or doesn't know, stops the program with the reason: nothing is asked of the
    /// model, no chat opens, and the host is stopped and disposed before the caller hears of it. A name marked as
    /// optional is still refused when nobody knows it.
    /// </summary>
    [TestCaseSource(nameof(Unusable))]
    public async Task AToolsetThatCantBeUsed_StopsTheProgram_BeforeAnyRequest(string named, string reason)
    {
        var program = new TerminalProgram("hello", "exit");
        ToolsetException? refused = null;

        await program.RunAsync(async host =>
        {
            try
            {
                await host.RunCliAsync([], [Web, named], "The opening.");
            }
            catch (ToolsetException unusable)
            {
                refused = unusable;
            }
        });

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.StartWith(reason));
            Assert.That(program.Model.Requests, Is.Empty);
            Assert.That(program.Output, Is.Empty, "no banner, no prompt");
            Assert.That(program.Steps, Is.EqualTo(new[] { "start", "stop", "dispose" }));
        });
    }

    /// <summary>
    /// A toolset named as optional that this host can't use is left out, and the chat opens on the rest.
    /// </summary>
    [Test]
    public async Task AnOptionalToolsetThatCantBeUsed_IsLeftOut()
    {
        var program = new TerminalProgram("hello", "exit");

        await program.RunAsync(host => host.RunCliAsync([], [Web, $"{Agents}?"]));

        Assert.That(program.Model.ToolNamesSent.Single(), Is.EquivalentTo(WebAndTheClock));
    }

    /// <summary>A program that names nothing chats on every toolset its host can load, the skills among them.</summary>
    [Test]
    public async Task WithNothingNamed_TheModelIsOfferedEveryToolset()
    {
        var program = new TerminalProgram("hello", "exit");

        await program.RunAsync(host => host.RunCliAsync([]));

        Assert.That(program.Model.ToolNamesSent.Single(), Is.SupersetOf(new[]
        {
            Clock, "UseSkill", "CreateSkill", nameof(FakePythonTools.PythonRun), nameof(FakeWebTools.FetchUrl)
        }));
    }
}
