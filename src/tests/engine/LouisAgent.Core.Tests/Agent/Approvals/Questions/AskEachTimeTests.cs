using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Agent.Approvals.Questions;

/// <summary>
/// A call the host's policy wants asked every time: its question says so to whoever shows it, however the reply is
/// read and after the chat is saved, and a yes runs that one call and no later one.
/// </summary>
public class AskEachTimeTests
{
    /// <summary>In a reply that streams, the question is marked by the time it is shown, and in the history.</summary>
    [Test]
    public async Task AQuestionInAStreamedReply_IsMarkedWhenItIsShown()
    {
        var (engine, _, chat) = Chat(Calls(Pay("c1", 5)));
        List<bool> markedWhenShown = [];

        await foreach (var update in engine.StreamPromptAsync(chat, "pay 5"))
            markedWhenShown.AddRange(QuestionsIn(update.Contents).Select(AskedEachTime.On));

        Assert.Multiple(() =>
        {
            Assert.That(markedWhenShown, Is.EqualTo(new[] { true }), "the question was shown without its mark");
            Assert.That(QuestionsIn(chat.Messages).Select(AskedEachTime.On), Is.EqualTo(new[] { true }));
        });
    }

    /// <summary>In a reply read whole, the question the chat keeps is marked too.</summary>
    [Test]
    public async Task AQuestionInAReplyReadWhole_IsMarked()
    {
        var (engine, _, chat) = Chat(Calls(Pay("c1", 5)));

        await engine.ProcessPromptAsync(chat, "pay 5");

        Assert.That(QuestionsIn(chat.Messages).Select(AskedEachTime.On), Is.EqualTo(new[] { true }),
            "the question was kept without its mark");
    }

    /// <summary>Such a call never runs before its answer, and a yes runs it once.</summary>
    [Test]
    public async Task ACall_WaitsForTheYes_AndRunsOnce()
    {
        var (engine, tools, chat) = Chat(Calls(Pay("c1", 5)), Says());
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        Assert.That(tools.Paid, Is.Empty, "the call ran before anyone was asked");

        engine.AnswerApproval(chat, QuestionsIn(chat.Messages).Single().RequestId, ApprovalChoice.Approved);
        await StreamAsync(engine.StreamAnswersAsync(chat));

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>After a yes, the very same call is a new question, marked as the first one was.</summary>
    [Test]
    public async Task TheSameCall_IsAskedAgainAfterAYes()
    {
        var (engine, tools, chat) = Chat(Calls(Pay("c1", 5)), Says(), Calls(Pay("c2", 5)), Says());
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        engine.AnswerApproval(chat, QuestionsIn(chat.Messages).Single().RequestId, ApprovalChoice.Approved);
        await StreamAsync(engine.StreamAnswersAsync(chat));

        var again = await StreamAsync(engine.StreamPromptAsync(chat, "again"));

        Assert.Multiple(() =>
        {
            Assert.That(QuestionsIn(again).Select(AskedEachTime.On), Is.EqualTo(new[] { true }),
                "an earlier yes answered the call");
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>
    /// One such call makes every call beside it a question, and only its own question is marked: the policy just asks
    /// about the other.
    /// </summary>
    [Test]
    public async Task ANeighbourThePolicyJustAsksAbout_CarriesNoMark()
    {
        var (engine, _, chat) = Chat(Calls(Pay("c1", 5), Tip("c2", 1)));

        var shown = await StreamAsync(engine.StreamPromptAsync(chat, "pay 5 and tip 1"));

        Assert.That(QuestionsIn(shown).Select(question => (question.ToolCall.CallId, AskedEachTime.On(question))),
            Is.EqualTo(new[] { ("c1", true), ("c2", false) }), "each question is marked by its own tool");
    }

    /// <summary>The mark is in the chat's history, so a question written as JSON and read back still has it.</summary>
    [Test]
    public async Task AQuestionWrittenAndReadBack_KeepsItsMark()
    {
        var (engine, _, chat) = Chat(Calls(Pay("c1", 5)));
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));

        string written = JsonSerializer.Serialize(chat.Messages, AIJsonUtilities.DefaultOptions);
        var read = JsonSerializer.Deserialize<List<ChatMessage>>(written, AIJsonUtilities.DefaultOptions) ?? [];

        Assert.That(QuestionsIn(read).Select(AskedEachTime.On), Is.EqualTo(new[] { true }),
            "the question lost its mark when the chat was saved");
    }

    /// <summary>A chat whose policy asks every time before it pays, its model following this script.</summary>
    private static (AgentEngine Engine, PayTools Tools, Conversation Chat) Chat(
        params Func<IList<ChatMessage>, ChatResponse>[] script)
    {
        var tools = new PayTools();
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(script),
                TestPaths.Agent(), new EngineLimits()).WithToolsets([tools, new TipTools()])
            .WithApprovals(new AsksEachTimeToPay()).WithAudit(InMemoryAuditSink.Shared).Build();
        return (engine, tools, engine.StartConversation());
    }

    /// <summary>The model makes these calls in one answer.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Calls(params FunctionCallContent[] calls) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, [.. calls]));

    /// <summary>The model says it is done.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says() => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, "done"));

    /// <summary>A call that pays the amount.</summary>
    private static FunctionCallContent Pay(string id, int amount) =>
        new(id, nameof(PayTools.Pay), new Dictionary<string, object?> { ["amount"] = amount });

    /// <summary>A call that tips the amount.</summary>
    private static FunctionCallContent Tip(string id, int amount) =>
        new(id, nameof(TipTools.Tip), new Dictionary<string, object?> { ["amount"] = amount });

    /// <summary>A turn streamed whole.</summary>
    private static async Task<List<ChatResponseUpdate>> StreamAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in turn) updates.Add(update);
        return updates;
    }

    /// <summary>The questions a turn showed.</summary>
    private static IEnumerable<ToolApprovalRequestContent> QuestionsIn(IEnumerable<ChatResponseUpdate> updates) =>
        QuestionsIn(updates.SelectMany(update => update.Contents));

    /// <summary>The questions these messages hold.</summary>
    private static IEnumerable<ToolApprovalRequestContent> QuestionsIn(IEnumerable<ChatMessage> messages) =>
        QuestionsIn(messages.SelectMany(message => message.Contents));

    /// <summary>The questions among these contents.</summary>
    private static IEnumerable<ToolApprovalRequestContent> QuestionsIn(IEnumerable<AIContent> contents) =>
        contents.OfType<ToolApprovalRequestContent>();

    /// <summary>A second tool that spends, which the policy just asks about.</summary>
    private sealed class TipTools
    {
        /// <summary>Tips the amount.</summary>
        [Description("Tips an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Tip([Description("The amount.")] int amount) => $"tipped {amount}";
    }

    /// <summary>A host's own policy that asks every time before it pays, and just asks about the rest.</summary>
    private sealed class AsksEachTimeToPay : IApprovalPolicy
    {
        /// <summary>Asks every time for the paying tool, and just asks for any other.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            tool == nameof(PayTools.Pay) ? ToolApproval.AskEachTime : ToolApproval.Ask;
    }
}
