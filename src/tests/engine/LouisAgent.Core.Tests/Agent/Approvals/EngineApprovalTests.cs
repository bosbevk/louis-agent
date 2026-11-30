using LouisAgent.Composition.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Agent.Approvals;

/// <summary>
/// The engine stops before a tool its host's policy asks about: the turn ends with the request, the tool unrun, and an
/// engine with no policy runs its tools as before.
/// </summary>
public class EngineApprovalTests
{
    /// <summary>
    /// With the default policy, a destructive tool's call ends the turn with a request for approval, and the tool
    /// never runs.
    /// </summary>
    [Test]
    public async Task ADestructiveCall_EndsTheTurnWithARequest_AndNeverRuns()
    {
        var tools = new PayTools();
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), Model(), TestPaths.Agent())
            .WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance).Build();

        var updates = await StreamAsync(engine);

        Assert.Multiple(() =>
        {
            Assert.That(updates.SelectMany(update => update.Contents).OfType<ToolApprovalRequestContent>()
                .Select(request => request.ToolCall.CallId), Is.EqualTo(new[] { "c1" }));
            Assert.That(tools.Paid, Is.Empty, "the destructive tool ran before its approval");
        });
    }

    /// <summary>An engine built with no policy runs its tools as it always has.</summary>
    [Test]
    public async Task AnEngineWithNoPolicy_RunsTheCall()
    {
        var tools = new PayTools();
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), Model(), TestPaths.Agent())
            .WithToolsets([tools]).Build();

        await StreamAsync(engine);

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>A model that calls Pay with 5, then says it is done.</summary>
    private static FakeChatClient Model() => new(
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent("c1", "Pay", new Dictionary<string, object?> { ["amount"] = 5 })])),
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));

    /// <summary>One turn streamed through the engine, every update kept.</summary>
    private static async Task<List<ChatResponseUpdate>> StreamAsync(AgentEngine engine)
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in engine.StreamPromptAsync(engine.StartConversation(), "pay 5"))
            updates.Add(update);
        return updates;
    }

    /// <summary>A destructive tool that keeps the amounts it paid.</summary>
    private sealed class PayTools
    {
        /// <summary>The amounts paid, in order.</summary>
        public List<int> Paid { get; } = [];

        /// <summary>Pays the amount.</summary>
        [Description("Pays an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Pay([Description("The amount.")] int amount)
        {
            Paid.Add(amount);
            return $"paid {amount}";
        }
    }
}
