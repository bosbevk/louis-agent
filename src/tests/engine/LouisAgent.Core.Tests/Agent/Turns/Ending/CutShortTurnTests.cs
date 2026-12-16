using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Turns.Ending.CutShortChat;

namespace LouisAgent.Core.Tests.Agent.Turns.Ending;

/// <summary>
/// A streamed turn that fails, is stopped or whose client leaves keeps the tool calls that ran, each with its result or
/// one that says it may have run, and nothing half written, so the next turn's model knows what was done.
/// </summary>
public class CutShortTurnTests
{
    /// <summary>The result of the call that ran before most turns here are cut short.</summary>
    private const string Paid = "c1 = paid 1";

    /// <summary>What the tool loop tells the model of the call that always fails.</summary>
    private const string Jammed = "Error: Function failed. Exception: the till is jammed";

    /// <summary>
    /// Failing rounds in a row don't cut the turn short, and when its provider then does, every one of them is kept.
    /// </summary>
    [Test]
    public async Task FailingRounds_ThenAProvidersFailure_KeepWhatRan()
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Pay))), Round(Call("c2", nameof(TillTools.Jam))),
            Round(Call("c3", nameof(TillTools.Jam))), Round(Call("c4", nameof(TillTools.Jam))),
            Round(Call("c5", nameof(TillTools.Jam))), Answer.Failing(new TextContent("Half an ans"))
        ]);

        Assert.ThrowsAsync<HttpRequestException>(() => chat.SayAsync("pay"));

        await AssertKeptAndSentAsync(chat, "assistant: Pay c1", $"tool: {Paid}",
            "assistant: Jam c2", $"tool: c2 = {Jammed}", "assistant: Jam c3", $"tool: c3 = {Jammed}",
            "assistant: Jam c4", $"tool: c4 = {Jammed}", "assistant: Jam c5", $"tool: c5 = {Jammed}");
    }

    /// <summary>A provider that fails midway through the answer loses that half, not the call before it.</summary>
    [Test]
    public async Task AProvidersFailure_KeepsWhatRan()
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Pay))), Answer.Failing(new TextContent("Half an ans"))
        ]);

        Assert.ThrowsAsync<HttpRequestException>(() => chat.SayAsync("pay"));

        await AssertKeptAndSentAsync(chat, "assistant: Pay c1", $"tool: {Paid}");
    }

    /// <summary>The person's stop midway through the answer does the same.</summary>
    [Test]
    public async Task AStop_KeepsWhatRan()
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Pay))), Answer.Hanging(new TextContent("Half an ans"))
        ]);

        Assert.CatchAsync<OperationCanceledException>(() => chat.StopAtAsync("pay", update => update.Text.Length > 0));

        await AssertKeptAndSentAsync(chat, "assistant: Pay c1", $"tool: {Paid}");
    }

    /// <summary>A client that leaves as it is shown a call leaves it closed, whether it ran by then or not.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AClientLeavingAtACall_LeavesItClosed(bool paced)
    {
        using var chat = new CutShortChat([Round(Call("c1", nameof(TillTools.PaySlowly)))], paced);

        await chat.LeaveAtAsync("pay", Holds<FunctionCallContent>);

        await AssertKeptAndSentAsync(chat, "assistant: PaySlowly c1", $"tool: {Closed("c1")}");
    }

    /// <summary>A client that leaves as it is shown a result leaves the call with it.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AClientLeavingAtAResult_LeavesTheResult(bool paced)
    {
        using var chat = new CutShortChat([Round(Call("c1", nameof(TillTools.Pay))), Answer.Hanging()], paced);

        await chat.LeaveAtAsync("pay", Holds<FunctionResultContent>);

        await AssertKeptAndSentAsync(chat, "assistant: Pay c1", $"tool: {Paid}");
    }

    /// <summary>A client that leaves midway through the answer leaves the call and not the half answer.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AClientLeavingMidText_LeavesNoHalfAnswer(bool paced)
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Pay))), Answer.Hanging(new TextContent("Half an answer to "))
        ], paced);

        await chat.LeaveAtAsync("pay", update => update.Text.Length > 0);

        await AssertKeptAndSentAsync(chat, "assistant: Pay c1", $"tool: {Paid}");
    }

    /// <summary>
    /// A thought the model was still writing is never kept, since it has no signature, and a finished round's thought
    /// is kept with its own.
    /// </summary>
    [Test]
    public async Task HalfAThought_IsNeverKept()
    {
        using var chat = new CutShortChat([
            Round(new TextReasoningContent("A whole thought."),
                new TextReasoningContent(null) { ProtectedData = "signed" }, Call("c1", nameof(TillTools.Pay))),
            Answer.Failing(new TextReasoningContent("Half a tho"))
        ]);

        Assert.ThrowsAsync<HttpRequestException>(() => chat.SayAsync("pay"));

        await AssertKeptAndSentAsync(chat, "assistant: thought A whole thought. [signed] | Pay c1", $"tool: {Paid}");
    }

    /// <summary>
    /// A round stopped in its second call hands neither result back, so both calls are closed, in one message.
    /// </summary>
    [Test]
    public async Task ARoundStoppedInItsSecondCall_HasBothClosed()
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Pay)), Call("c2", nameof(TillTools.PaySlowly)))
        ]);
        chat.Tools.WhilePaying = chat.Stop;

        Assert.CatchAsync<OperationCanceledException>(() => chat.SayAsync("pay", chat.Stopping));

        Assert.That(chat.Tools.Paid, Is.EqualTo(2));
        await AssertKeptAndSentAsync(chat, "assistant: Pay c1 | PaySlowly c2",
            $"tool: {Closed("c1")} | {Closed("c2")}");
    }

    /// <summary>
    /// A client that leaves at a request for approval leaves the round before it and not the request, so nothing waits
    /// for an answer.
    /// </summary>
    [Test]
    public async Task ACutAnswersRequestForApproval_IsNotKept()
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Look))), Round(Call("c2", nameof(TillTools.Pay)))
        ], approvals: AskBeforeDestructive.Instance);

        await chat.LeaveAtAsync("pay", Holds<ToolApprovalRequestContent>);

        Assert.That(chat.Conversation.ApprovalsOutstanding, Is.Zero);
        await AssertKeptAndSentAsync(chat, "assistant: Look c1", "tool: c1 = empty");
    }

    /// <summary>A request the audit record can't take stops the turn, which keeps only the round before it.</summary>
    [Test]
    public async Task ARequestTheRecordCantTake_IsNotKept()
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Look))), Round(Call("c2", nameof(TillTools.Pay)))
        ], approvals: AskBeforeDestructive.Instance);
        chat.Sink.FailsDecision = DecisionKind.Asked;

        Assert.ThrowsAsync<AuditUnavailableException>(() => chat.SayAsync("pay"));

        Assert.That(chat.Conversation.ApprovalsOutstanding, Is.Zero);
        await AssertKeptAndSentAsync(chat, "assistant: Look c1", "tool: c1 = empty");
    }

    /// <summary>
    /// An approved call stopped midway runs once, and the chat holds it with the one result that says it may have run.
    /// </summary>
    [Test]
    public async Task AnApprovedCallStoppedMidway_RunsOnce_AndHasOneResult()
    {
        using var chat = new CutShortChat([Round(Call("c1", nameof(TillTools.PaySlowly)))],
            approvals: AskBeforeDestructive.Instance);
        await chat.SayAsync("pay");
        chat.Approve();
        chat.Tools.WhilePaying = chat.Stop;

        Assert.CatchAsync<OperationCanceledException>(() => chat.ResumeAsync(chat.Stopping));
        await chat.GoOnAsync("did it pay?");

        Assert.Multiple(() =>
        {
            Assert.That(chat.Tools.Paid, Is.EqualTo(1), "the call ran again");
            Assert.That(chat.Held,
                Is.EqualTo(new[]
                {
                    "user: pay", "assistant: asks c1", "user: approves c1", "assistant: PaySlowly c1",
                    $"tool: {Closed("c1")}", "user: did it pay?", "assistant: Done."
                }));
            Assert.That(chat.SentLast,
                Is.EqualTo(new[]
                {
                    "user: pay", "assistant: PaySlowly c1", $"tool: {Closed("c1")}", "user: did it pay?"
                }));
        });
    }

    /// <summary>
    /// An answer carried on after the output limit, then cut short, keeps the part before the limit, the notice and
    /// the round after it, each once.
    /// </summary>
    [Test]
    public async Task ACarriedOnAnswerCutShort_KeepsEachPartOnce()
    {
        using var chat = new CutShortChat([
            Round(Call("c1", nameof(TillTools.Pay))),
            Round(new TextContent("Part one.")) with { Finish = ChatFinishReason.Length },
            Round(Call("c2", nameof(TillTools.Pay))), Answer.Failing(new TextContent("Half of pa"))
        ]);

        Assert.ThrowsAsync<HttpRequestException>(() => chat.SayAsync("pay"));

        await AssertKeptAndSentAsync(chat, "assistant: Pay c1", $"tool: {Paid}", "assistant: Part one.",
            $"user: {TurnRunner.ContinueAfterCutOffMessage}", "assistant: Pay c2", "tool: c2 = paid 2");
    }

    /// <summary>
    /// An answer asked for the tool it owes, then cut short, keeps its words, the notice and the round after it, each
    /// once.
    /// </summary>
    [Test]
    public async Task AnAnswerAskedForItsEndingToolCutShort_KeepsEachPartOnce()
    {
        using var chat = new CutShortChat([
            Round(new TextContent("Here it is.")), Round(Call("c1", nameof(TillTools.Look))),
            Answer.Failing(new TextContent("Half an ans"))
        ]);
        var guide = new TurnIdentity("guide", IsDemonstration: false, nameof(TillTools.Offer));
        var owed = new EndWithToolHoles(nameof(TillTools.Offer));
        var onlyOwed = new OnlyOwedToolHoles(nameof(TillTools.Look), nameof(TillTools.Offer));

        using (TurnIdentity.Use(guide))
            Assert.ThrowsAsync<HttpRequestException>(() => chat.SayAsync("pay"));

        await AssertKeptAndSentAsync(chat, "assistant: Here it is.",
            $"user: {MessageText.Format(AgentToolMessage.EndWithTool, owed)}", "assistant: Look c1",
            $"tool: c1 = {MessageText.Format(AgentToolMessage.OnlyOwedTool, onlyOwed)}");
    }

    /// <summary>
    /// The chat holds exactly these after the person's words, and its next request sends them as they are, then the
    /// person's new words, so every call has its result right after it.
    /// </summary>
    private static async Task AssertKeptAndSentAsync(CutShortChat chat, params string[] kept)
    {
        Assert.That(chat.Held, Is.EqualTo((string[])["user: pay", .. kept]));

        await chat.GoOnAsync("go on");

        Assert.That(chat.SentLast, Is.EqualTo((string[])["user: pay", .. kept, "user: go on"]));
    }

    /// <summary>One whole answer of the model.</summary>
    private static Answer Round(params AIContent[] contents) => new(contents);

    /// <summary>The update holds content of this kind.</summary>
    private static bool Holds<TContent>(ChatResponseUpdate update) where TContent : AIContent =>
        update.Contents.OfType<TContent>().Any();
}
