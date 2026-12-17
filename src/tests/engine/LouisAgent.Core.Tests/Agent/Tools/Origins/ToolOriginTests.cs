using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools.Origins;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Testing.Replay;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Tools.Origins;

/// <summary>
/// A tool that came from another server says so from wherever it is asked: the engine's list, and the copy a chat sends
/// its model.
/// </summary>
public class ToolOriginTests
{
    /// <summary>Where the marked tool came from.</summary>
    private static readonly ToolOrigin Gate = new("gate");

    private ReplayFolder _folder = null!;

    /// <summary>Makes the test's replay folder.</summary>
    [SetUp]
    public void SetUp() => _folder = new ReplayFolder();

    /// <summary>Deletes the test's replay folder.</summary>
    [TearDown]
    public void TearDown() => _folder.Dispose();

    /// <summary>A tool carries its origin through the recording and the audit an engine puts around it.</summary>
    [Test]
    public void TheOrigin_SurvivesTheEnginesWrappers()
    {
        AgentEngine engine = EngineOver(new FakeChatClient());

        Assert.That(OriginsOf(engine.Tools), Is.EqualTo(GateAloneIsMarked));
    }

    /// <summary>It carries it still in a chat's request, frozen and waiting for a person as it is there.</summary>
    [Test]
    public async Task TheOrigin_SurvivesAChatsWrappers()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        AgentEngine engine = EngineOver(model);

        await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), "look"))
        {
        }

        IList<AITool> sent = model.Requests.Single().Options!.Tools!;
        Assert.Multiple(() =>
        {
            Assert.That(sent.Single(tool => tool.Name == "gate_look"), Is.InstanceOf<ApprovalRequiredAIFunction>());
            Assert.That(OriginsOf(sent), Is.EqualTo(GateAloneIsMarked));
        });
    }

    /// <summary>The origins expected of an engine: the server's tool its server, the engine's own clock none.</summary>
    private static readonly Dictionary<string, ToolOrigin?> GateAloneIsMarked = new()
    {
        ["GetToday"] = null,
        ["gate_look"] = Gate,
    };

    /// <summary>Each tool's origin, by its name.</summary>
    private static Dictionary<string, ToolOrigin?> OriginsOf(IEnumerable<AITool> tools) =>
        tools.ToDictionary(tool => tool.Name, ToolOrigin.Of);

    /// <summary>An engine that keeps recordings and an audit, with one tool another server gave.</summary>
    private AgentEngine EngineOver(IChatClient model)
    {
        var marked = new AIFunctionFactoryOptions
        {
            Name = "gate_look",
            AdditionalProperties = new Dictionary<string, object?> { [ToolOrigin.Key] = Gate },
        };
        AIFunction look = AIFunctionFactory.Create(() => "seen", marked);
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([look]).WithReplay(_folder.Store).WithApprovals(AskBeforeDestructive.Instance)
            .WithAudit(InMemoryAuditSink.Shared).Build();
    }
}
