using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals;

/// <summary>
/// A visitor may approve nothing, so a call the host's policy would ask about is refused in a visitor's turn, whatever
/// the policy: the tool never runs, no request is left waiting, and the model reads the refusal as the call's
/// result. Everything else follows the policy, and an owner's turn is asked as before.
/// </summary>
public class VisitorApprovalTests
{
    /// <summary>A visitor's turn, as the host marks it.</summary>
    private static readonly TurnIdentity Visitor = new("guesthouse", IsDemonstration: true) { IsVisitor = true };

    /// <summary>The owner's turn in the same identity.</summary>
    private static readonly TurnIdentity Owner = new("guesthouse", IsDemonstration: true);

    /// <summary>
    /// A call the policy asks about, every time or not, is refused in a visitor's turn, by the default policy and by
    /// one of the host's own.
    /// </summary>
    [TestCaseSource(nameof(PoliciesThatAsk))]
    public async Task AnAskInAVisitorsTurn_IsRefused_AndLeavesNothingWaiting(IApprovalPolicy policy)
    {
        var tools = new PayTools();
        var engine = Engine(tools, policy);
        var conversation = engine.StartConversation();

        var contents = await TurnAsync(engine, conversation, Visitor);

        var results = contents.OfType<FunctionResultContent>().Select(result => result.Result?.ToString()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.Empty, "a visitor's turn ran an owner's call");
            Assert.That(contents.OfType<ToolApprovalRequestContent>(), Is.Empty, "a visitor was asked");
            Assert.That(conversation.ApprovalsOutstanding, Is.Zero);
            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results, Has.One.Contains("'Pay' was NOT run: this chat may not use it"));
            Assert.That(contents.OfType<TextContent>().Select(text => text.Text), Does.Contain("done"));
        });
    }

    /// <summary>A call the policy runs runs in a visitor's turn too.</summary>
    [Test]
    public async Task ARunInAVisitorsTurn_Runs()
    {
        var tools = new PayTools();
        var engine = Engine(tools, new Always(ToolApproval.Run));

        await TurnAsync(engine, engine.StartConversation(), Visitor);

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>The owner is asked, as the policy says.</summary>
    [Test]
    public async Task AnAskInTheOwnersTurn_IsARequest()
    {
        var tools = new PayTools();
        var engine = Engine(tools, AskBeforeDestructive.Instance);
        var conversation = engine.StartConversation();

        var contents = await TurnAsync(engine, conversation, Owner);

        Assert.Multiple(() =>
        {
            Assert.That(contents.OfType<ToolApprovalRequestContent>().Count(), Is.EqualTo(1));
            Assert.That(conversation.ApprovalsOutstanding, Is.EqualTo(1));
            Assert.That(tools.Paid, Is.Empty);
        });
    }

    /// <summary>A call the policy refuses is refused in the owner's turn too.</summary>
    [Test]
    public async Task ARefusalInTheOwnersTurn_IsRefused()
    {
        var tools = new PayTools();
        var engine = Engine(tools, new Always(ToolApproval.Refuse));

        var contents = await TurnAsync(engine, engine.StartConversation(), Owner);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.Empty);
            Assert.That(contents.OfType<ToolApprovalRequestContent>(), Is.Empty);
        });
    }

    /// <summary>
    /// Asking another agent changes nothing itself: what the asked agent does is gated in its own session. So the
    /// default policy lets a visitor's chat ask, and the asked agent's own calls meet the visitor rule there.
    /// </summary>
    [Test]
    public void AskingAnotherAgent_IsNotDestructive_SoTheDefaultRunsIt()
    {
        var effect = ToolEffect.Of(typeof(AskAgentTools).GetMethod(nameof(AskAgentTools.AskAgent))!);

        Assert.Multiple(() =>
        {
            Assert.That(effect.Destructive, Is.False);
            Assert.That(effect.OpenWorld, Is.True);
            Assert.That(AskBeforeDestructive.Instance.Decide(effect, nameof(AskAgentTools.AskAgent), Visitor),
                Is.EqualTo(ToolApproval.Run));
        });
    }

    /// <summary>
    /// The default, a host's own policy that asks about everything, and one that asks about everything every time.
    /// </summary>
    private static IEnumerable<TestCaseData> PoliciesThatAsk()
    {
        yield return new TestCaseData(AskBeforeDestructive.Instance).SetArgDisplayNames("default");
        yield return new TestCaseData(new Always(ToolApproval.Ask)).SetArgDisplayNames("asks");
        yield return new TestCaseData(new Always(ToolApproval.AskEachTime)).SetArgDisplayNames("asks every time");
    }

    /// <summary>An engine with the paying tool, under the policy, on a model that pays 5 and then says done.</summary>
    private static AgentEngine Engine(PayTools tools, IApprovalPolicy policy)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("c1", "Pay", new Dictionary<string, object?> { ["amount"] = 5 })])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(policy).WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>One turn as the identity, every piece of every update it streamed.</summary>
    private static async Task<List<AIContent>> TurnAsync(AgentEngine engine, Conversation conversation,
        TurnIdentity identity)
    {
        using var _ = TurnIdentity.Use(identity);
        var contents = new List<AIContent>();
        await foreach (var update in engine.StreamPromptAsync(conversation, "pay 5"))
            contents.AddRange(update.Contents);
        return contents;
    }

    /// <summary>A host's own policy that decides the same for every tool.</summary>
    private sealed class Always(ToolApproval approval) : IApprovalPolicy
    {
        /// <summary>The one answer, whatever the tool.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => approval;
    }
}
