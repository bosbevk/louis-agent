using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Evals.Transcripts;
using LouisAgent.SessionStream;
using static LouisAgent.Evals.Tests.Transcripts.StreamEvents;

namespace LouisAgent.Evals.Tests.Transcripts;

/// <summary>
/// A turn's stream, as the API writes it, becomes what happened in the turn: the answer as sent, each tool call with
/// its result as the agent got it, the turn's error, and its cost.
/// </summary>
public class TurnTranscriptsTests
{
    private const string Ask = "What is louis-agent?";
    private static readonly TimeSpan Took = TimeSpan.FromSeconds(7);

    /// <summary>The answer is the text deltas joined in the order they came; thinking is never part of it.</summary>
    [Test]
    public void TextDeltas_JoinIntoTheAnswer_InOrder()
    {
        SessionEvent[] events =
            [Started(), TextOpened(0), Thinking("hmm"), Text("An AI agent "), Text("framework in C#."), Closed(0)];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Ask, Is.EqualTo(Ask));
        Assert.That(transcript.Answer, Is.EqualTo("An AI agent framework in C#."));
        Assert.That(transcript.Error, Is.Null);
    }

    /// <summary>
    /// Text written in two blocks, before a call and after it, reads as two paragraphs, as the chat draws each block
    /// on its own: the last word of one never runs into the first of the next. The pieces one block streams in join
    /// with nothing between them, since they are one paragraph.
    /// </summary>
    [Test]
    public void TextInTwoBlocks_ReadsAsTwoParagraphs()
    {
        SessionEvent[] events =
        [
            Started(), TextOpened(0), Text("I'm decid"), Text("ing now."), Closed(0),
            ToolUse("t1", "DecideCase", """{"decision":"person"}"""), ToolResult("t1", "Decided."),
            TextOpened(3), Text("I decided this case "), Text("goes to a person."), Closed(3)
        ];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Answer, Is.EqualTo("I'm deciding now.\n\nI decided this case goes to a person."));
    }

    /// <summary>A tool call is its name and its input, and its result is the result block whole.</summary>
    [Test]
    public void AToolCall_HasItsNameAndInput_AndItsResultWhole()
    {
        SessionEvent[] events =
        [
            Started(), ToolUse("t1", "ReadDoc", """{"path":"docs/README.md"}"""),
            ToolResult("t1", "# Docs\nThe whole page, line by line."), Text("It is a framework.")
        ];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        var expected = new ToolCallTranscript("ReadDoc", """{"path":"docs/README.md"}""",
            "# Docs\nThe whole page, line by line.");
        Assert.That(transcript.Calls, Is.EqualTo(new[] { expected }));
    }

    /// <summary>
    /// The answer a call that ends the turn carries is part of the answer, after any text: the person reads it, so
    /// the facts and the judge do too. A refused call's answer was never shown, so it isn't.
    /// </summary>
    [Test]
    public void AnEndingCallsAnswer_IsPartOfTheAnswer_UnlessItWasRefused()
    {
        SessionEvent[] events =
        [
            Started(), Text("Hi."), ToolUse("t1", "Offer", """{"answer":"Not this.","question":"Q?"}"""),
            ToolResult("t1", "Error: not offered.", failed: true),
            ToolUse("t2", "Offer", """{"answer":"Two ways in.","question":"Q?"}"""), ToolResult("t2", "Offered.")
        ];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Answer, Is.EqualTo("Hi.\n\nTwo ways in."));
    }

    /// <summary>
    /// A refused call that would have carried the answer is no other call: words written before it, beside the call
    /// that then carried the same answer, are still the answer said twice, read once.
    /// </summary>
    [Test]
    public void WordsBeforeARefusedCall_BesideTheCallThatCarriesThem_AreReadOnce()
    {
        SessionEvent[] events =
        [
            Started(), Text("Two ways in."), ToolUse("t1", "Offer", """{"answer":"Two ways in.","question":"Q?"}"""),
            ToolResult("t1", "Error: not offered.", failed: true),
            ToolUse("t2", "Offer", """{"answer":"Two ways in.","question":"Q?"}"""), ToolResult("t2", "Offered.")
        ];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Answer, Is.EqualTo("Two ways in."));
    }

    /// <summary>
    /// Words written beside the call that carries the answer, after the turn's last other call, are the answer said
    /// twice: the person reads the call's own, once. Words before that other call stay.
    /// </summary>
    [Test]
    public void WordsWrittenBesideTheCallThatCarriesThem_AreReadOnce()
    {
        SessionEvent[] events =
        [
            Started(), Text("Let me look."), ToolUse("t1", "ShowPage", "{}"), ToolResult("t1", "Shown."),
            Text("Two ways in."), ToolUse("t2", "Offer", """{"answer":"Two ways in.","question":"Q?"}"""),
            ToolResult("t2", "Offered.")
        ];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Answer, Is.EqualTo("Let me look.\n\nTwo ways in."));
    }

    /// <summary>
    /// Words beside the call that say more than its answer are the answer the person needs, so nothing is lost: a
    /// call's answer the words already hold is read once, inside them, and words the answer doesn't hold stay.
    /// </summary>
    [TestCase("The page is about a bakery's morning. Here are ways on.", "Here are ways on.",
        "The page is about a bakery's morning. Here are ways on.")]
    [TestCase("The page is about a bakery's morning.", "Here are ways on.",
        "The page is about a bakery's morning.\n\nHere are ways on.")]
    [TestCase("The hosts are the terminal, a web app and an API, each on one engine, so it runs anywhere.",
        "The hosts it names are the terminal, a web app and an API, each on one engine.",
        "The hosts are the terminal, a web app and an API, each on one engine, so it runs anywhere.")]
    public void WordsBesideTheCallThatSayMore_AreNeverLost(string written, string carried, string read)
    {
        SessionEvent[] events =
        [
            Started(), Text(written),
            ToolUse("t1", "Offer", $$"""{"answer":"{{carried}}","question":"Q?"}"""), ToolResult("t1", "Offered.")
        ];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Answer, Is.EqualTo(read));
    }

    /// <summary>A result the stream marks as an error is a failed call.</summary>
    [Test]
    public void AResultThatFailed_IsMarkedFailed()
    {
        SessionEvent[] events =
            [Started(), ToolUse("t1", "ReadDoc", "{}"), ToolResult("t1", "Error: no such doc.", failed: true)];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Calls.Single().Failed, Is.True);
    }

    /// <summary>An error event is the turn's error, its own message.</summary>
    [Test]
    public void AnErrorEvent_IsTheTurnsError()
    {
        SessionEvent[] events = [Started(), Text("Let me "), Failed("The model is overloaded.")];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Error, Is.EqualTo("The model is overloaded."));
        Assert.That(transcript.Answer, Is.EqualTo("Let me"));
    }

    /// <summary>The cost and its currency are the turn's last usage numbers, on its end.</summary>
    [Test]
    public void TheCost_ComesFromTheTurnsLastUsage()
    {
        SessionEvent[] events = [Started(), Text("Hi."), Stopped(0.0042m, "USD")];

        var cost = TurnTranscripts.CostOf(events);

        Assert.That(cost, Is.EqualTo(new TurnCost(0.0042m, "USD")));
    }

    /// <summary>A failed turn still carries the usage it reached, and that is its cost.</summary>
    [Test]
    public void AFailedTurnsCost_IsTheUsageOnItsError()
    {
        SessionEvent[] events = [Started(), Failed("Overloaded.", 0.0007m, "USD")];

        var cost = TurnTranscripts.CostOf(events);

        Assert.That(cost, Is.EqualTo(new TurnCost(0.0007m, "USD")));
    }

    /// <summary>Usage nobody could price is a null cost, never 0, and so is a turn with no usage at all.</summary>
    [Test]
    public void ATurnWithNoPricedUsage_HasANullCost()
    {
        SessionEvent[] unpriced = [Started(), Text("Hi."), Stopped(null, null)];
        SessionEvent[] noUsage = [Started(), Text("Hi.")];

        Assert.That(TurnTranscripts.CostOf(unpriced), Is.EqualTo(new TurnCost(null, null)));
        Assert.That(TurnTranscripts.CostOf(noUsage), Is.EqualTo(new TurnCost(null, null)));
    }

    /// <summary>
    /// An asked agent's own work stays out of this turn's calls, while the call to <c>AskAgent</c> and its result,
    /// the asked agent's answer, are among them.
    /// </summary>
    [Test]
    public void AnAskedAgentsEvents_AreNotThisTurnsCalls_WhileTheAskIs()
    {
        const string askInput = """{"address":"triage.sorter","message":"Sort this."}""";
        SessionEvent[] events =
        [
            Started(), ToolUse("t1", "AskAgent", askInput),
            AskedAgents("t1", "content_block_start", ToolUseJson("c1", "ReadTable", "{}")),
            AskedAgents("t1", "content_block_delta",
                """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Sorted."}}"""),
            ToolResult("t1", "Sorted."), Text("The sorter sorted it.")
        ];

        var transcript = TurnTranscripts.Of(Ask, events, Took);

        Assert.That(transcript.Calls, Is.EqualTo(new[] { new ToolCallTranscript("AskAgent", askInput, "Sorted.") }));
        Assert.That(transcript.Answer, Is.EqualTo("The sorter sorted it."));
    }

    /// <summary>
    /// The pair an asked agent's own start names is kept on the call that asked it, whichever way the pair was
    /// chosen, one for each ask in the order they were asked.
    /// </summary>
    [Test]
    public void AnAskedAgentsStart_FillsTheCallsRanOn_PerCall()
    {
        SessionEvent[] events =
        [
            Started(), ToolUse("t1", "AskAgent", """{"address":"triage.sorter","message":"a"}"""),
            AskedAgents("t1", "message_start", ChildStart("haiku", "medium")),
            ToolResult("t1", "Sorted."),
            ToolUse("t2", "AskAgent", """{"address":"triage.reviewer","message":"b"}"""),
            AskedAgents("t2", "message_start", ChildStart("sonnet", "high")),
            ToolResult("t2", "Reviewed."), ToolUse("t3", "ReadDoc", "{}"), ToolResult("t3", "page")
        ];

        var calls = TurnTranscripts.Of(Ask, events, Took).Calls;

        Assert.That(calls[0].RanOn, Is.EqualTo(new[] { "haiku at medium" }));
        Assert.That(calls[1].RanOn, Is.EqualTo(new[] { "sonnet at high" }));
        Assert.That(calls[2].RanOn, Is.Null, "a call that asked no agent");
    }

    /// <summary>An asked agent whose start names no pair leaves the call with none.</summary>
    [Test]
    public void AnAskedAgentsStartWithNoPair_LeavesRanOnNone()
    {
        SessionEvent[] events =
        [
            Started(), ToolUse("t1", "AskAgent", """{"address":"triage.sorter","message":"a"}"""),
            AskedAgents("t1", "message_start", """{"type":"message_start","message":{"session_id":"c1"}}"""),
            ToolResult("t1", "Sorted.")
        ];

        var calls = TurnTranscripts.Of(Ask, events, Took).Calls;

        Assert.That(calls.Single().RanOn, Is.Null);
    }

    /// <summary>Two turns that read alike, with the same pairs, say the same thing; another pair is another thing.</summary>
    [Test]
    public void ACallsRanOn_IsComparedByItsPairs()
    {
        var same = new ToolCallTranscript("AskAgent", "{}", "ok", false, ["haiku at low"]);
        var alike = new ToolCallTranscript("AskAgent", "{}", "ok", false, ["haiku at low"]);
        var other = new ToolCallTranscript("AskAgent", "{}", "ok", false, ["haiku at high"]);

        Assert.That(alike, Is.EqualTo(same));
        Assert.That(alike.GetHashCode(), Is.EqualTo(same.GetHashCode()));
        Assert.That(other, Is.Not.EqualTo(same));
        Assert.That(new ToolCallTranscript("AskAgent", "{}", "ok"), Is.Not.EqualTo(same));
    }

    /// <summary>An asked agent's start, as the API writes it, naming the model and effort it runs on.</summary>
    private static string ChildStart(string model, string effort) =>
        $$$"""{"type":"message_start","message":{"session_id":"c1","model":"{{{model}}}","effort":"{{{effort}}}"}}""";

    /// <summary>How long the turn took is the time it was given, since the stream holds no clock.</summary>
    [Test]
    public void TheTimeItTook_IsTheOneItWasGiven()
    {
        var transcript = TurnTranscripts.Of(Ask, [Started(), Text("Hi.")], Took);

        Assert.That(transcript.Took, Is.EqualTo(Took));
    }
}
