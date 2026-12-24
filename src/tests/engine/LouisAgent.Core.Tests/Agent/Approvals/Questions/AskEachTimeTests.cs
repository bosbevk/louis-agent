using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Agent.Approvals.Questions;

/// <summary>
/// A call the host's policy wants asked every time: its question says so to whoever shows it, however the reply is
/// read and after the chat is saved, and it takes only a yes that runs that one call, or a no.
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

    /// <summary>
    /// "Yes for this chat" isn't one of the answers: it is refused, nothing runs, the question waits as before, and a
    /// plain yes still runs the call.
    /// </summary>
    [Test]
    public async Task AYesForThisChat_IsRefused_AndTheQuestionStillWaits()
    {
        var (engine, tools, chat) = Chat(Calls(Pay("c1", 5)), Says());
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));

        var receipt = Answer(engine, chat, "c1", ApprovalChoice.ApprovedForThisChat);

        Assert.Multiple(() =>
        {
            Assert.That(receipt, Is.EqualTo(NotOffered(outstanding: 1)));
            Assert.That(chat.ApprovalsAnswered, Is.False, "the refused answer let the turn go on");
            Assert.That(StagesOf(engine, chat), Is.EqualTo(new[] { ApprovalStage.Waiting }));
            Assert.That(tools.Paid, Is.Empty);
        });

        Answer(engine, chat, "c1", ApprovalChoice.Approved);
        await StreamAsync(engine.StreamAnswersAsync(chat));

        Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>
    /// A refused answer touches only its own question: the answers given before it stay, the questions beside it wait
    /// for theirs, and the set goes on as each was answered.
    /// </summary>
    [Test]
    public async Task ARefusedAnswerInASet_LeavesTheOthersAsTheyWere()
    {
        var (engine, tools, chat) = Chat(Calls(Tip("c1", 1), Pay("c2", 5), Tip("c3", 3)), Says());
        await StreamAsync(engine.StreamPromptAsync(chat, "tip 1, pay 5 and tip 3"));
        Answer(engine, chat, "c1", ApprovalChoice.Approved);

        var refused = Answer(engine, chat, "c2", ApprovalChoice.ApprovedForThisChat);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.EqualTo(NotOffered(outstanding: 2)));
            Assert.That(StagesOf(engine, chat),
                Is.EqualTo(new[] { ApprovalStage.Answered, ApprovalStage.Waiting, ApprovalStage.Waiting }));
        });

        Answer(engine, chat, "c3", ApprovalChoice.Rejected);
        Answer(engine, chat, "c2", ApprovalChoice.Approved);
        await StreamAsync(engine.StreamAnswersAsync(chat));

        Assert.Multiple(() =>
        {
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
            Assert.That(ResultsIn(chat), Has.One.EqualTo("tipped 1").And.None.EqualTo("tipped 3"));
        });
    }

    /// <summary>
    /// A call the policy just asks about still takes a yes for this chat, also beside one that is asked about every
    /// time, and then runs unasked.
    /// </summary>
    [Test]
    public async Task ANeighbourThePolicyJustAsksAbout_StillTakesAYesForThisChat()
    {
        var (engine, _, chat) = Chat(Calls(Pay("c1", 5), Tip("c2", 1)), Says(), Calls(Tip("c3", 1)), Says());
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5 and tip 1"));

        var receipt = Answer(engine, chat, "c2", ApprovalChoice.ApprovedForThisChat);
        Assert.That(receipt.Status, Is.EqualTo(ApprovalAnswerStatus.Recorded), "the neighbour's yes wasn't taken");

        Answer(engine, chat, "c1", ApprovalChoice.Approved);
        await StreamAsync(engine.StreamAnswersAsync(chat));
        var next = await StreamAsync(engine.StreamPromptAsync(chat, "tip 1 again"));

        Assert.Multiple(() =>
        {
            Assert.That(QuestionsIn(next), Is.Empty, "the tip was asked about again");
            Assert.That(ResultsIn(chat).Count(result => result == "tipped 1"), Is.EqualTo(2));
        });
    }

    /// <summary>
    /// A yes for this chat, given while the policy just asked, no longer answers the call once the policy asks every
    /// time, in the chat it was given in and in that chat brought back.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AYesForThisChatFromBefore_NoLongerCounts(bool broughtBack)
    {
        var policy = new AsksEachTimeToPay { EachTime = false };
        var (engine, tools, chat) = Chat(policy, Calls(Pay("c1", 5)), Says(), Calls(Pay("c2", 5)), Says());
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        var before = Answer(engine, chat, "c1", ApprovalChoice.ApprovedForThisChat);
        await StreamAsync(engine.StreamAnswersAsync(chat));
        Assert.That((before.Status, tools.Paid.Count), Is.EqualTo((ApprovalAnswerStatus.Recorded, 1)));

        policy.EachTime = true;
        var open = broughtBack ? BroughtBack(engine, chat) : chat;
        var next = await StreamAsync(engine.StreamPromptAsync(open, "again"));

        Assert.Multiple(() =>
        {
            Assert.That(QuestionsIn(next).Select(AskedEachTime.On), Is.EqualTo(new[] { true }),
                "the earlier yes answered the call");
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>A question that waits in a chat brought back takes no more than it did before.</summary>
    [Test]
    public async Task AQuestionInAChatBroughtBack_StillRefusesAYesForThisChat()
    {
        var (engine, tools, chat) = Chat(Calls(Pay("c1", 5)), Says());
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));

        var open = BroughtBack(engine, chat);
        var receipt = Answer(engine, open, "c1", ApprovalChoice.ApprovedForThisChat);

        Assert.Multiple(() =>
        {
            Assert.That(receipt, Is.EqualTo(NotOffered(outstanding: 1)));
            Assert.That(tools.Paid, Is.Empty);
        });
    }

    /// <summary>
    /// Whoever runs the program sees the refusal: one line that names the question, and none for the yes after it.
    /// </summary>
    [Test]
    [NonParallelizable]
    public async Task ARefusedAnswer_LeavesOneLineInTheLog()
    {
        var (engine, _, chat) = Chat(Calls(Pay("c1", 5)));
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        string question = QuestionsIn(chat.Messages).Single().RequestId;

        string logged = LoggedBy(() =>
        {
            Answer(engine, chat, "c1", ApprovalChoice.ApprovedForThisChat);
            Answer(engine, chat, "c1", ApprovalChoice.Approved);
        });

        var lines = logged.Split('\n').Where(line => line.Contains(question)).ToList();
        Assert.That(lines, Has.Count.EqualTo(1), "one line for the refused answer, and none for the yes");
        Assert.That(lines[0], Does.StartWith($"[WARN] The answer to request {question} was refused (not_offered)"));
    }

    /// <summary>The person's answer to the question about this call.</summary>
    private static ApprovalAnswerReceipt Answer(AgentEngine engine, Conversation chat, string call,
        ApprovalChoice choice)
    {
        var question = QuestionsIn(chat.Messages).Single(asked => asked.ToolCall.CallId == call);
        return engine.AnswerApproval(chat, question.RequestId, choice);
    }

    /// <summary>What the engine says of an answer the question doesn't take, with this many still waiting.</summary>
    private static ApprovalAnswerReceipt NotOffered(int outstanding) =>
        new(ApprovalAnswerStatus.NotOffered, outstanding);

    /// <summary>Where each question of the chat stands, in the order asked.</summary>
    private static IEnumerable<ApprovalStage> StagesOf(AgentEngine engine, Conversation chat) =>
        engine.ApprovalStates(chat).Approvals.Select(state => state.Stage);

    /// <summary>What the calls that ran gave back.</summary>
    private static IEnumerable<string?> ResultsIn(Conversation chat) =>
        chat.Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>()
            .Select(result => result.Result?.ToString());

    /// <summary>The chat brought back from its messages written and read as JSON, as a store keeps them.</summary>
    private static Conversation BroughtBack(AgentEngine engine, Conversation chat)
    {
        string written = JsonSerializer.Serialize(chat.Messages.Skip(1), AIJsonUtilities.DefaultOptions);
        var read = JsonSerializer.Deserialize<List<ChatMessage>>(written, AIJsonUtilities.DefaultOptions) ?? [];
        return engine.ResumeConversation(chat.Messages[0].Text, savedTools: null, read);
    }

    /// <summary>What the engine's log lines said on stderr while this ran.</summary>
    private static string LoggedBy(Action run)
    {
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        try
        {
            AgentLogging.Configure(null);
            run();
        }
        finally
        {
            Console.SetError(original);
        }

        return stderr.ToString();
    }

    /// <summary>A chat whose policy asks every time before it pays, its model following this script.</summary>
    private static (AgentEngine Engine, PayTools Tools, Conversation Chat) Chat(
        params Func<IList<ChatMessage>, ChatResponse>[] script) => Chat(new AsksEachTimeToPay(), script);

    /// <summary>A chat under this policy, its model following this script.</summary>
    private static (AgentEngine Engine, PayTools Tools, Conversation Chat) Chat(IApprovalPolicy policy,
        params Func<IList<ChatMessage>, ChatResponse>[] script)
    {
        var tools = new PayTools();
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(script),
                TestPaths.Agent(), new EngineLimits()).WithToolsets([tools, new TipTools()])
            .WithApprovals(policy).WithAudit(InMemoryAuditSink.Shared).Build();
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
        /// <summary>Whether it asks every time before it pays; off, it just asks about that too.</summary>
        public bool EachTime { get; set; } = true;

        /// <summary>Asks every time for the paying tool, and just asks for any other.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            EachTime && tool == nameof(PayTools.Pay) ? ToolApproval.AskEachTime : ToolApproval.Ask;
    }
}
