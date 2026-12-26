using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.EngineTools.ToolSearch;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.ToolSearch;
using LouisAgent.Core.Llm.ToolSearch;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Agent.Approvals.Questions;

/// <summary>
/// A question goes without the mark only when its tool is on the list the turn opened with and isn't asked about every
/// time, so when in doubt a yes counts once.
/// </summary>
public class UnlistedToolTests
{
    /// <summary>
    /// A name the model made up, beside a call the policy just asks about, is a question too, and it gets the mark.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AQuestionForAToolNotOnTheTurnsList_IsMarked(bool streamed)
    {
        var (engine, chat) = Chat(Calls(Call("c1", nameof(DeskTools.Tip)), Call("c2", "Refund")));

        await SayAsync(engine, chat, streamed);

        Assert.That(MarksIn(chat), Is.EqualTo(new[] { ("c1", false), ("c2", true) }),
            "when in doubt, a yes counts once");
    }

    /// <summary>
    /// The tools a search finds are on the turn's list from its start, so each question is marked as the policy says of
    /// its own tool.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AToolTheSearchFinds_IsMarkedAsThePolicySays(bool streamed)
    {
        var search = new FunctionCallContent("c1", nameof(ToolSearchTools.FindTool),
            new Dictionary<string, object?> { ["query"] = "pay an amount and tip an amount" });
        var (engine, chat) = Chat(Calls(search),
            Calls(Call("c2", nameof(DeskTools.Pay)), Call("c3", nameof(DeskTools.Tip))));

        await SayAsync(engine, chat, streamed);

        var found = chat.Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(found.Result?.ToString(), Does.Contain(nameof(DeskTools.Pay)), "the search didn't find it");
            Assert.That(MarksIn(chat), Is.EqualTo(new[] { ("c2", true), ("c3", false) }));
        });
    }

    /// <summary>
    /// A tool that isn't a function can't be what a call runs, so one with the same name earlier on the list doesn't
    /// take the mark away.
    /// </summary>
    [Test]
    public void AToolThatIsNoFunction_IsNotTakenForTheCallsOwn()
    {
        var pay = AIFunctionFactory.Create(new DeskTools().Pay, nameof(DeskTools.Pay));
        var gated = ToolGate.Gate([new HostedPay(), pay], new DeskPolicy(), identity: null);
        var question = new ToolApprovalRequestContent("r1", Call("c1", nameof(DeskTools.Pay)));

        AskedEachTime.Mark([question], gated);

        Assert.That(AskedEachTime.On(question), Is.True, "the question followed a tool the loop never runs");
    }

    /// <summary>
    /// A chat on a desk whose tools wait to be found, under a policy that asks each time before it pays, its model
    /// following this script.
    /// </summary>
    private static (AgentEngine Engine, Conversation Chat) Chat(
        params Func<IList<ChatMessage>, ChatResponse>[] script)
    {
        var settings = TestPaths.Agent();
        settings.ToolSearch = ToolSearchMode.On;
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(script), settings, new EngineLimits())
            .WithToolsets([new DeskTools()]).WithToolSearch(new SearchingProvider(), new HashSet<string>())
            .WithApprovals(new DeskPolicy()).WithAudit(InMemoryAuditSink.Shared).Build();
        return (engine, engine.StartConversation());
    }

    /// <summary>The model makes these calls in one answer.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Calls(params FunctionCallContent[] calls) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, [.. calls]));

    /// <summary>A call with no arguments.</summary>
    private static FunctionCallContent Call(string id, string tool) =>
        new(id, tool, new Dictionary<string, object?>());

    /// <summary>One turn, its reply streamed or read whole.</summary>
    private static async Task SayAsync(AgentEngine engine, Conversation chat, bool streamed)
    {
        if (!streamed)
        {
            await engine.ProcessPromptAsync(chat, "go");
            return;
        }

        await foreach (var _ in engine.StreamPromptAsync(chat, "go"))
        {
            // Read to its end, since the turn runs only while it is read.
        }
    }

    /// <summary>Each question the chat holds, by its call, and whether it is marked.</summary>
    private static IEnumerable<(string Call, bool Marked)> MarksIn(Conversation chat) =>
        chat.Messages.SelectMany(message => message.Contents).OfType<ToolApprovalRequestContent>()
            .Select(question => (question.ToolCall.CallId, AskedEachTime.On(question)));

    /// <summary>A provider that can search, and sends the tools as they are.</summary>
    private sealed class SearchingProvider : IToolSearch
    {
        /// <inheritdoc />
        public bool Available => true;

        /// <inheritdoc />
        public IChatClient Around(IChatClient inner, Func<IReadOnlySet<string>> deferred) => inner;
    }

    /// <summary>A tool the provider runs itself, with the paying tool's name.</summary>
    private sealed class HostedPay : AITool
    {
        /// <inheritdoc />
        public override string Name => nameof(DeskTools.Pay);
    }

    /// <summary>A desk that pays and tips.</summary>
    private sealed class DeskTools
    {
        /// <summary>Pays an amount.</summary>
        [Description("Pay an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Pay() => "paid";

        /// <summary>Tips an amount.</summary>
        [Description("Tip an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Tip() => "tipped";
    }

    /// <summary>Asks each time before it pays, just asks before a tip, and runs the rest.</summary>
    private sealed class DeskPolicy : IApprovalPolicy
    {
        /// <inheritdoc />
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => tool switch
        {
            nameof(DeskTools.Pay) => ToolApproval.AskEachTime,
            nameof(DeskTools.Tip) => ToolApproval.Ask,
            _ => ToolApproval.Run
        };
    }
}
