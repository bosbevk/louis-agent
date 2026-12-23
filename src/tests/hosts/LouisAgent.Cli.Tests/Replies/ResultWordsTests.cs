using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Replies;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests.Replies;

/// <summary>
/// The word a tool's result is shown with is true. A call that never ran doesn't read "done", and one that ran, or may
/// have, never reads as if it didn't, since a person would then repeat it.
/// </summary>
public class ResultWordsTests
{
    /// <summary>What a call the person refused is shown as.</summary>
    private const string Refused = "refused: you said no";

    /// <summary>What a reading tool that ran is shown as.</summary>
    private const string NoteRead = "done: a note";

    /// <summary>A line that stands for Ctrl+C while the person is being asked, a read that gives no line.</summary>
    private const string StopHere = "(Ctrl+C)";

    /// <summary>A call the person said no to reads refused, and never done.</summary>
    [Test]
    public async Task ACallSaidNoTo_ReadsRefused()
    {
        string[] results = await ChatAsync(["pay 5", "n"], _ => Reply(Pay("c1", 5)), _ => Says("Not paid."));

        Assert.That(results, Is.EqualTo(new[] { Refused }));
    }

    /// <summary>A yes and a no in one reply: each result says which call it is, and only the yes ran.</summary>
    [Test]
    public async Task AYesAndANo_EachNameTheirCall()
    {
        string[] results = await ChatAsync(["pay both", "y", "n"],
            _ => Reply(Pay("c1", 5), Pay("c2", 7)), _ => Says("Paid one."));

        Assert.That(results, Is.EqualTo(new[]
        {
            "refused, Pay amount=7: you said no",
            "done, Pay amount=5: paid 5"
        }));
    }

    /// <summary>A call allowed for the chat runs beside one the person refuses, so it reads done.</summary>
    [Test]
    public async Task ACallAllowedEarlier_BesideANo_ReadsDone()
    {
        string[] results = await ChatAsync(["pay 5", "a", "pay both", "n"],
            _ => Reply(Pay("c1", 5)), _ => Says("Paid."),
            _ => Reply(Pay("c2", 5), Pay("c3", 7)), _ => Says("Paid one."));

        Assert.That(results, Is.EqualTo(new[]
        {
            "done: paid 5",
            "refused, Pay amount=7: you said no",
            "done, Pay amount=5: paid 5"
        }));
    }

    /// <summary>
    /// After a stop at the second question the whole set reads not run at the next message, the call said yes to too.
    /// </summary>
    [Test]
    public async Task AfterAStop_TheWholeSet_ReadsNotRun()
    {
        string[] results = await ChatAsync(["pay both", "y", StopHere, "hello"],
            _ => Reply(Pay("c1", 5), Pay("c2", 7)), _ => Says("Hello."));

        Assert.That(results, Is.EqualTo(new[] { NotRun(5), NotRun(7) }));
    }

    /// <summary>After a stop a call allowed for the chat reads not run too: it was held back with the rest.</summary>
    [Test]
    public async Task AfterAStop_ACallAllowedEarlier_ReadsNotRunToo()
    {
        string[] results = await ChatAsync(["pay 5", "a", "pay both", StopHere, "hello"],
            _ => Reply(Pay("c1", 5)), _ => Says("Paid."),
            _ => Reply(Pay("c2", 5), Pay("c3", 7)), _ => Says("Hello."));

        Assert.That(results, Is.EqualTo(new[] { "done: paid 5", NotRun(5), NotRun(7) }));
    }

    /// <summary>A call stopped while it ran gets its line, just before the chat says the reply was stopped.</summary>
    [Test]
    public async Task ACallStoppedWhileItRan_ReadsMayHaveRun()
    {
        string screen = await PlayAsync(["wait"], sink: null, _ => Reply(Call("c1", nameof(BenchTools.Wait))));

        Assert.That(screen.ReplaceLineEndings("\n"), Does.Contain($"  > Wait \n    {MayHaveRun()}\n\n[stopped]\n"));
    }

    /// <summary>
    /// A reply that breaks off on an error gives each call still open its line, under the text it broke off in.
    /// </summary>
    [Test]
    public void CallsCutOffByAnError_EachReadMayHaveRun()
    {
        var output = new StringWriter();
        var printer = new TurnPrinter(new PlainScreen(output), new CallStates());

        Assert.ThrowsAsync<IOException>(() =>
            printer.PrintAsync(BrokenOffAsync(Pay("c1", 5), Pay("c2", 7), new TextContent("Paying"))));

        string shown = $"Paying\n    {MayHaveRun("Pay amount=5")}\n    {MayHaveRun("Pay amount=7")}\n";
        Assert.That(output.ToString().ReplaceLineEndings("\n"), Does.EndWith(shown));
    }

    /// <summary>
    /// A call that runs after a dropped set reads done, in the same reply and on the next message, even one that has a
    /// dropped call's id.
    /// </summary>
    [TestCase("c9")]
    [TestCase("c1")]
    public async Task ACallThatRunsAfterADroppedSet_ReadsDone(string laterId)
    {
        string[] results = await ChatAsync(["pay both", "y", StopHere, "hello", "read again"],
            _ => Reply(Pay("c1", 5), Pay("c2", 7)),
            _ => Reply(Read(laterId)), _ => Says("Read."),
            _ => Reply(Read(laterId)), _ => Says("Read again."));

        Assert.That(results, Is.EqualTo(new[] { NotRun(5), NotRun(7), NoteRead, NoteRead }));
    }

    /// <summary>A call that runs after a refused one, under the same id, reads done.</summary>
    [Test]
    public async Task ACallThatRunsAfterARefusedOne_WithItsId_ReadsDone()
    {
        string[] results = await ChatAsync(["pay 5", "n"],
            _ => Reply(Pay("c1", 5)), _ => Reply(Read("c1")), _ => Says("Read."));

        Assert.That(results, Is.EqualTo(new[] { Refused, NoteRead }));
    }

    /// <summary>
    /// The engine never sends back a refused call whose id already had a result, so a call that then runs with that id
    /// reads done, and never refused.
    /// </summary>
    [Test]
    public async Task ACallThatRunsAfterARefusedOne_WhoseIdHadAResult_ReadsDone()
    {
        string[] results = await ChatAsync(["read", "pay 5", "n"],
            _ => Reply(Read("c1")), _ => Says("Read."),
            _ => Reply(Pay("c1", 5)), _ => Reply(Read("c1")), _ => Says("Read again."));

        Assert.That(results, Is.EqualTo(new[] { NoteRead, NoteRead }));
    }

    /// <summary>
    /// After a stop at a question about such an id the chat can't tell the next call with it from the dropped one, so
    /// that call reads may have run, and never not run.
    /// </summary>
    [Test]
    public async Task ACallThatRunsAfterADroppedOne_WhoseIdHadAResult_ReadsMayHaveRun()
    {
        string[] results = await ChatAsync(["read", "pay 5", StopHere, "hello"],
            _ => Reply(Read("c1")), _ => Says("Read."),
            _ => Reply(Pay("c1", 5)), _ => Reply(Read("c1")), _ => Says("Read again."));

        Assert.That(results, Is.EqualTo(new[] { NoteRead, MayHaveRun() }));
    }

    /// <summary>A call that was cut off has a result in the engine's history too, so its id is never marked.</summary>
    [Test]
    public async Task ACallThatRunsAfterARefusedOne_WhoseIdWasCutOff_ReadsDone()
    {
        string[] results = await ChatAsync(["wait", "pay 5", "n"],
            _ => Reply(Call("c1", nameof(BenchTools.Wait))),
            _ => Reply(Pay("c1", 5)), _ => Reply(Read("c1")), _ => Says("Read."));

        Assert.That(results, Is.EqualTo(new[] { MayHaveRun(), NoteRead }));
    }

    /// <summary>
    /// What the model writes between a call and its result never shares the result's line, and a line it ended itself
    /// isn't ended twice.
    /// </summary>
    [TestCase("Reading", false)]
    [TestCase("Reading\n", false)]
    [TestCase("Reading", true)]
    public async Task WordsAfterACall_LeaveItsResultALineOfItsOwn(string words, bool thinks)
    {
        AIContent written = thinks ? new TextReasoningContent(words) : new TextContent(words);

        string screen = await PlayAsync(["read"], sink: null, _ => Reply(Read("c1"), written), _ => Says("Read."));

        Assert.That(screen.ReplaceLineEndings("\n"),
            Does.Contain($"  > ReadNote \nReading\n    {NoteRead}\nRead.\n"));
    }

    /// <summary>
    /// A stop that comes before the dropped calls are sent back leaves them to the message after, where they still
    /// read not run, one allowed for the chat too, and a call that runs after them reads done.
    /// </summary>
    [TestCase("c9")]
    [TestCase("c2")]
    public async Task AStopBeforeTheDroppedCallsCome_KeepsTheirWord_AndNoOther(string laterId)
    {
        var sink = new StopAtDecision(DecisionKind.WrittenOver);
        string screen = await PlayAsync(["pay 5", "a", "pay both", StopHere, "hello", "hello again"], sink,
            _ => Reply(Pay("c1", 5)), _ => Says("Paid."),
            _ => Reply(Pay("c2", 5), Pay("c3", 7)),
            _ => Reply(Read(laterId)), _ => Says("Read."));

        Assert.Multiple(() =>
        {
            Assert.That(Results(screen), Is.EqualTo(new[] { "done: paid 5", NotRun(5), NotRun(7), NoteRead }));
            Assert.That(screen.Split(MessageText.Format(CliUserText.Stopped)), Has.Length.EqualTo(3), "stopped twice");
        });
    }

    /// <summary>A stop just after a no carries the word into the next message, where the call comes back.</summary>
    [Test]
    public async Task AStopAfterANo_StillReadsRefused_OnTheNextMessage()
    {
        string screen = await PlayAsync(["pay 5", "n", "hello"], new StopAtDecision(DecisionKind.Rejected),
            _ => Reply(Pay("c1", 5)), _ => Says("Hello."));

        Assert.That(Results(screen), Is.EqualTo(new[] { Refused }));
    }

    /// <summary>
    /// A call beside the dropped ones that the chat never asked about reads not run only when the engine dropped
    /// exactly that many more. One too many or too few, and it may have run.
    /// </summary>
    [TestCase(1)]
    [TestCase(3)]
    public async Task WhenTheNumbersDontMatch_TheCallAllowedEarlier_ReadsMayHaveRun(int dropped)
    {
        var calls = new CallStates();
        calls.MarkNotRun([Asked(Pay("c2", 7))]);
        string[] ids = [.. Enumerable.Range(1, dropped).Select(id => $"request {id}")];

        string[] results = await PrintAsync(calls, new ApprovalsWrittenOverContent(ids),
            Pay("c1", 5), Pay("c2", 7), Answer("c1", "rejected"), Answer("c2", "rejected"));

        Assert.That(results, Is.EqualTo(new[] { MayHaveRun("Pay amount=5"), NotRun(7) }));
    }

    /// <summary>With no dropped call the chat knows beside it, a call that came before any word may have run.</summary>
    [Test]
    public async Task ADroppedCallAlone_ThatWasNeverAskedAbout_ReadsMayHaveRun()
    {
        string[] results = await PrintAsync(new CallStates(), new ApprovalsWrittenOverContent(["request 1"]),
            Pay("c1", 5), Answer("c1", "rejected"));

        Assert.That(results, Is.EqualTo(new[] { MayHaveRun() }));
    }

    /// <summary>
    /// A call takes its mark once: a second call with its id before any result is an ordinary one, and each result
    /// belongs to the earliest call still open.
    /// </summary>
    [Test]
    public async Task AMark_IsUsedUpByTheFirstCallWithItsId()
    {
        string[] results = await PrintAsync(Refusing(Pay("c1", 5)),
            Pay("c1", 5), Read("c1"), Answer("c1", "rejected"), Answer("c1", "a note"));

        Assert.That(results, Is.EqualTo(new[]
        {
            "refused, Pay amount=5: you said no",
            "done, ReadNote: a note"
        }));
    }

    /// <summary>
    /// A mark no call came back for is gone at the first word of the model's, thinking too, so a later call that has
    /// the id reads done.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AnUnusedMark_IsGone_AtTheModelsFirstWord(bool thinks)
    {
        AIContent word = thinks ? new TextReasoningContent("Hm.\n") : new TextContent("So.\n");

        string[] results = await PrintAsync(Refusing(Pay("c1", 5)), word, Read("c1"), Answer("c1", "a note"));

        Assert.That(results, Is.EqualTo(new[] { NoteRead }));
    }

    /// <summary>A mark no call came back for is gone at the first result too.</summary>
    [Test]
    public async Task AnUnusedMark_IsGone_AtTheFirstResult()
    {
        string[] results = await PrintAsync(Refusing(Pay("c1", 5)),
            Read("c8"), Answer("c8", "a note"), Read("c1"), Answer("c1", "a note"));

        Assert.That(results, Is.EqualTo(new[] { NoteRead, NoteRead }));
    }

    /// <summary>An exception is proof that a call ran, so it reads failed whatever the chat expected of it.</summary>
    [Test]
    public async Task ACallThatThrew_ReadsFailed_WhateverItsMark()
    {
        var threw = new FunctionResultContent("c1", "Error: jammed") { Exception = new IOException("jammed") };

        string[] results = await PrintAsync(Refusing(Pay("c1", 5)), Read("c1"), threw);

        Assert.That(results, Is.EqualTo(new[] { "failed: Error: jammed" }));
    }

    /// <summary>What a call of a set the person didn't finish is shown as, beside the others of it.</summary>
    private static string NotRun(int amount) => $"not run, Pay amount={amount}: you didn't answer every question";

    /// <summary>What a call nobody can be sure of is shown as, named when others were open with it.</summary>
    private static string MayHaveRun(string? call = null)
    {
        string named = call is null ? "may have run" : $"may have run, {call}";
        return $"{named}: it stopped before its answer came. Check before you repeat it";
    }

    /// <summary>Plays the lines on a chat with this model, and gives its result lines.</summary>
    private static async Task<string[]> ChatAsync(string[] lines,
        params Func<IList<ChatMessage>, ChatResponse>[] replies)
    {
        string screen = await PlayAsync(lines, sink: null, replies);
        return Results(screen);
    }

    /// <summary>Plays the lines on a chat with this model, and gives everything it wrote.</summary>
    private static async Task<string> PlayAsync(string[] lines, StopAtDecision? sink,
        params Func<IList<ChatMessage>, ChatResponse>[] replies)
    {
        var output = new StringWriter();
        var tools = new BenchTools();
        var input = new StoppingReader(lines);
        IAuditSink audit = sink is null ? InMemoryAuditSink.Shared : sink;
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(replies),
                TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new PayTools(), tools]).WithApprovals(AskBeforeDestructive.Instance)
            .WithAudit(audit).Build();
        var chat = new ConsoleChat(engine, input, output);
        tools.Stop = input.Stop = () => chat.TryStopReply();
        if (sink is not null) sink.Stop = input.Stop;

        await chat.RunAsync();

        return output.ToString();
    }

    /// <summary>Walks one reply of these pieces and gives its result lines.</summary>
    private static async Task<string[]> PrintAsync(CallStates calls, params AIContent[] pieces)
    {
        var output = new StringWriter();
        await new TurnPrinter(new PlainScreen(output), calls).PrintAsync(StreamAsync(pieces));
        return Results(output.ToString());
    }

    /// <summary>The result lines, without their indent; no other line of the chat starts four spaces in.</summary>
    private static string[] Results(string screen) =>
    [
        .. screen.ReplaceLineEndings("\n").Split('\n')
            .Where(line => line.StartsWith("    ", StringComparison.Ordinal)).Select(line => line.Trim())
    ];

    /// <summary>What the chat knows once the person said no to this call.</summary>
    private static CallStates Refusing(FunctionCallContent call)
    {
        var calls = new CallStates();
        calls.MarkAnswered([Asked(call)], [ApprovalChoice.Rejected]);
        return calls;
    }

    /// <summary>The reply's pieces, one at a time.</summary>
    private static async IAsyncEnumerable<ChatResponseUpdate> StreamAsync(params AIContent[] pieces)
    {
        await Task.Yield();
        foreach (var piece in pieces) yield return new ChatResponseUpdate(ChatRole.Assistant, [piece]);
    }

    /// <summary>The reply's pieces, and then its connection breaks.</summary>
    private static async IAsyncEnumerable<ChatResponseUpdate> BrokenOffAsync(params AIContent[] pieces)
    {
        await foreach (var update in StreamAsync(pieces)) yield return update;
        throw new IOException("the connection broke");
    }

    /// <summary>One reply of the model's.</summary>
    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A reply in words.</summary>
    private static ChatResponse Says(string text) => Reply(new TextContent(text));

    /// <summary>A call with no arguments.</summary>
    private static FunctionCallContent Call(string id, string tool) => new(id, tool);

    /// <summary>A call to pay the amount, which the person is asked about.</summary>
    private static FunctionCallContent Pay(string id, int amount) =>
        new(id, nameof(PayTools.Pay), new Dictionary<string, object?> { ["amount"] = amount });

    /// <summary>A call to read the note, which nobody is asked about.</summary>
    private static FunctionCallContent Read(string id) => Call(id, nameof(BenchTools.ReadNote));

    /// <summary>The question about the call.</summary>
    private static ToolApprovalRequestContent Asked(FunctionCallContent call) => new($"ask {call.CallId}", call);

    /// <summary>What the call with this id gave back.</summary>
    private static FunctionResultContent Answer(string id, string text) => new(id, text);

    /// <summary>Two tools nobody is asked about.</summary>
    private sealed class BenchTools
    {
        /// <summary>Stops the reply.</summary>
        internal Action Stop { get; set; } = () => { };

        /// <summary>Reads a note.</summary>
        [Description("Reads the note.")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string ReadNote() => "a note";

        /// <summary>Is stopped while it runs, and ends with the stop.</summary>
        [Description("Waits.")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public async Task<string> Wait(CancellationToken cancellationToken)
        {
            Stop();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return "waited";
        }
    }

    /// <summary>Hands out the lines, and stops the reply at each <see cref="StopHere"/>.</summary>
    private sealed class StoppingReader(string[] lines) : TextReader
    {
        /// <summary>Which line comes next.</summary>
        private int _next;

        /// <summary>Stops the reply.</summary>
        public Action Stop { get; set; } = () => { };

        /// <summary>The next line; none at a stop, or once they run out.</summary>
        public override string? ReadLine()
        {
            string? line = _next < lines.Length ? lines[_next++] : null;
            if (line is not StopHere) return line;
            Stop();
            return null;
        }
    }

    /// <summary>
    /// An audit record that stops the reply as it is given the first decision of this kind, so the reply ends before
    /// the engine sends any call back.
    /// </summary>
    private sealed class StopAtDecision(DecisionKind kind) : IAuditSink
    {
        /// <summary>It has stopped a reply, and lets the rest pass.</summary>
        private bool _stopped;

        /// <summary>Stops the reply.</summary>
        public Action Stop { get; set; } = () => { };

        /// <summary>Always ready.</summary>
        public void EnsureReady()
        {
        }

        /// <summary>Nothing to open.</summary>
        public Task<int> OpenAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        /// <summary>Takes the record, or stops the reply and ends with it.</summary>
        public Task WriteAsync(AuditEvent record, CancellationToken cancellationToken)
        {
            if (_stopped || record is not AuditEvent.Decision decision || decision.Decided != kind)
                return Task.CompletedTask;

            _stopped = true;
            Stop();
            return Task.FromCanceled(cancellationToken);
        }
    }
}
