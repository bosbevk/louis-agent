using System.Text.Json;
using System.Text.Json.Nodes;
using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Core.Agent.Replay;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Testing.Replay;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Replay;

/// <summary>
/// A tool's answers recorded under the session's trial and played back when the model is. Each tool here
/// counts its runs: a replay with the model must never run it, and a replay with a live model always does.
/// </summary>
public class RecordedToolTests
{
    /// <summary>The trial the tests record into and replay from.</summary>
    private const string Trial = "r1:a:1/t1";

    /// <summary>A fresh replay folder for each test.</summary>
    private ReplayFolder _folder = null!;

    /// <summary>How many times the tool under test ran.</summary>
    private int _runs;

    /// <summary>Makes the test's replay folder and sets the count to nothing.</summary>
    [SetUp]
    public void SetUp()
    {
        _folder = new ReplayFolder();
        _runs = 0;
    }

    /// <summary>Deletes the test's replay folder.</summary>
    [TearDown]
    public void TearDown() => _folder.Dispose();

    /// <summary>A record a tool may answer with, as the packs' tools sometimes do.</summary>
    private sealed record Found(int Count, string First);

    /// <summary>A search tool that answers this text, counting its runs.</summary>
    private AIFunction Search(string answer) =>
        AIFunctionFactory.Create((string query) =>
        {
            _runs++;
            return answer;
        }, "SearchDocs");

    /// <summary>The tool under test: <paramref name="inner"/> recorded around, over the test's store.</summary>
    private AIFunction Recorded(AIFunction inner) => (AIFunction)RecordedTool.Around(inner, _folder.Store);

    /// <summary>The session's replay for the duration of a block.</summary>
    private static IDisposable Flow(WebReplayMode web, bool model) =>
        SessionReplay.Use(new SessionReplay(web, Trial, model));

    /// <summary>The arguments a model would send for a search of this query.</summary>
    private static AIFunctionArguments Query(string query) => new() { ["query"] = query };

    /// <summary>What a value reads as to the model: its JSON, whether the tool gave text or a JSON value.</summary>
    private static string Json(object? value) => JsonSerializer.Serialize(value, AIJsonUtilities.DefaultOptions);

    /// <summary>
    /// A live run records the answer and hands it on unchanged; a free replay answers from the recording, even when
    /// the tool would now answer something else, and never runs it.
    /// </summary>
    [Test]
    public async Task ARecordedAnswer_IsPlayedBackWithTheModel_AndTheToolIsNeverRun()
    {
        object? live;
        using (Flow(WebReplayMode.Record, model: false))
            live = await Recorded(Search("3 lines")).InvokeAsync(Query("payment"));

        object? replayed;
        using (Flow(WebReplayMode.Replay, model: true))
            replayed = await Recorded(Search("4 lines, the docs changed")).InvokeAsync(Query("payment"));

        Assert.Multiple(() =>
        {
            Assert.That(Json(live), Is.EqualTo(Json("3 lines")));
            Assert.That(Json(replayed), Is.EqualTo(Json("3 lines")));
            Assert.That(_runs, Is.EqualTo(1), "only the live run ran the tool");
        });
    }

    /// <summary>
    /// The same tool asked the same thing twice in one trial, by two calls, can answer two things (a run read back
    /// before and after it grew): each call is replayed with its own answer, by the model's id for the call, even in
    /// the other order.
    /// </summary>
    [Test]
    public async Task TwoCallsWithTheSameArguments_EachReplayTheirOwnAnswer()
    {
        int asked = 0;
        var grows = AIFunctionFactory.Create((string query) => ++asked == 1 ? "1 step" : "2 steps", "ReadRun");
        using (Flow(WebReplayMode.Record, model: false))
        {
            await CallAsync(Recorded(grows), "toolu_first", Query("run-1"));
            await CallAsync(Recorded(grows), "toolu_second", Query("run-1"));
        }

        object? second, first;
        using (Flow(WebReplayMode.Replay, model: true))
        {
            second = await CallAsync(Recorded(grows), "toolu_second", Query("run-1"));
            first = await CallAsync(Recorded(grows), "toolu_first", Query("run-1"));
        }

        Assert.Multiple(() =>
        {
            Assert.That(Json(first), Is.EqualTo(Json("1 step")));
            Assert.That(Json(second), Is.EqualTo(Json("2 steps")));
        });
    }

    /// <summary>Invokes a tool as the model's call with this id, the way the tool loop does.</summary>
    private static async Task<object?> CallAsync(AIFunction tool, string callId, AIFunctionArguments arguments)
    {
        ToolLoop.Calling(new FunctionInvocationContext
        {
            CallContent = new FunctionCallContent(callId, tool.Name),
            Function = tool,
            Arguments = arguments
        });
        try
        {
            return await tool.InvokeAsync(arguments);
        }
        finally
        {
            ToolLoop.Calling(null);
        }
    }

    /// <summary>
    /// The tool loop's current call, which only the loop may set: a class derived from it, for the test to set it
    /// as the loop would.
    /// </summary>
    private sealed class ToolLoop(IChatClient inner) : FunctionInvokingChatClient(inner)
    {
        /// <summary>Sets the call the loop is running now, or none.</summary>
        public static void Calling(FunctionInvocationContext? context) => CurrentContext = context;
    }

    /// <summary>An answer that is a record comes back as the same JSON the live tool gave the model.</summary>
    [Test]
    public async Task ARecordAnswer_IsPlayedBackAsTheSameJson()
    {
        var tool = AIFunctionFactory.Create(() =>
        {
            _runs++;
            return new Found(3, "README.md");
        }, "CountDocs");

        object? live;
        using (Flow(WebReplayMode.Record, model: false))
            live = await Recorded(tool).InvokeAsync(new AIFunctionArguments());
        object? replayed;
        using (Flow(WebReplayMode.Replay, model: true))
            replayed = await Recorded(tool).InvokeAsync(new AIFunctionArguments());

        Assert.That(Json(replayed), Is.EqualTo(Json(live)));
        Assert.That(_runs, Is.EqualTo(1));
    }

    /// <summary>
    /// A call is keyed by compact JSON, with no line break in it, so a recording made on Linux answers on Windows:
    /// indented JSON breaks its lines with the system's own newline, and a key with arguments then missed.
    /// </summary>
    [Test]
    public async Task ACallsKey_HoldsNoLineBreak_SoItAnswersOnEverySystem()
    {
        using (Flow(WebReplayMode.Record, model: false))
            await Recorded(Search("3 lines")).InvokeAsync(Query("payment"));

        string index = File.ReadAllText(_folder.Trials.Single());
        string key = JsonNode.Parse(index)!["key"]!.GetValue<string>();
        // The arguments sit in the key as a JSON string, so a line break in them reads there as an escape.
        Assert.That(key, Does.Not.Contain(@"\n").And.Not.Contain(@"\r"), key);
    }

    /// <summary>A tool that failed on the live run fails again on the replay, with the same message, unrun.</summary>
    [Test]
    public async Task AFailure_IsPlayedBackWithItsMessage()
    {
        var tool = AIFunctionFactory.Create((string query) =>
        {
            _runs++;
            throw new InvalidOperationException("The docs root is not set.");
#pragma warning disable CS0162 // A tool must say what it answers, even one that only fails.
            return "";
#pragma warning restore CS0162
        }, "SearchDocs");

        using (Flow(WebReplayMode.Record, model: false))
            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await Recorded(tool).InvokeAsync(Query("payment")));

        using (Flow(WebReplayMode.Replay, model: true))
        {
            var replayed = Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await Recorded(tool).InvokeAsync(Query("payment")));
            Assert.That(replayed!.Message, Is.EqualTo("The docs root is not set."));
        }

        Assert.That(_runs, Is.EqualTo(1));
    }

    /// <summary>A call the recording never saw, by its arguments too, is a named miss; the tool isn't run.</summary>
    [Test]
    public async Task ACallTheRecordingNeverSaw_IsAMiss_NamingTheTool()
    {
        using (Flow(WebReplayMode.Record, model: false))
            await Recorded(Search("3 lines")).InvokeAsync(Query("payment"));

        using (Flow(WebReplayMode.Replay, model: true))
        {
            var miss = Assert.ThrowsAsync<ToolReplayMissException>(async () =>
                await Recorded(Search("3 lines")).InvokeAsync(Query("pricing")));
            Assert.That(miss!.Message, Does.Contain("SearchDocs").And.Contain(Trial));
        }

        Assert.That(_runs, Is.EqualTo(1));
    }

    /// <summary>
    /// With no trial, and in a replay that asks a live model, the tool runs as it is and nothing is recorded: a live
    /// model's new calls need the real tool.
    /// </summary>
    [Test]
    public async Task WithNoTrial_OrALiveModel_TheToolRuns()
    {
        object? alone = await Recorded(Search("3 lines")).InvokeAsync(Query("payment"));
        object? withLiveModel;
        using (Flow(WebReplayMode.Replay, model: false))
            withLiveModel = await Recorded(Search("4 lines")).InvokeAsync(Query("payment"));

        Assert.Multiple(() =>
        {
            Assert.That(Json(alone), Is.EqualTo(Json("3 lines")));
            Assert.That(Json(withLiveModel), Is.EqualTo(Json("4 lines")));
            Assert.That(_runs, Is.EqualTo(2));
            Assert.That(_folder.Trials, Is.Empty, "nothing recorded");
        });
    }

    /// <summary>
    /// An agent's answer, framed where the tool writes it, replays byte for byte, and the same answer framed again
    /// after the recording, as the oversized-result guard frames, gives the same bytes: the boundary is the text's own.
    /// </summary>
    [Test]
    public async Task AFramedAnswer_ReplaysTheSameBytes()
    {
        var agent = new OutsideSource(OutsideSourceKind.AgentAnswer, "testprod");
        string framed = new OutsideText(agent, "Booked for Friday.").Framed();

        object? live;
        using (Flow(WebReplayMode.Record, model: false))
            live = await Recorded(Search(framed)).InvokeAsync(Query("book"));

        object? replayed;
        using (Flow(WebReplayMode.Replay, model: true))
            replayed = await Recorded(Search("never run")).InvokeAsync(Query("book"));

        Assert.Multiple(() =>
        {
            Assert.That(Json(replayed), Is.EqualTo(Json(live)));
            Assert.That(Json(replayed), Is.EqualTo(Json(new OutsideText(agent, "Booked for Friday.").Framed())));
        });
    }

    /// <summary>
    /// The start an asked agent's session streams: its session's id, what it loaded, and the model and effort it runs
    /// on.
    /// </summary>
    private static readonly SubSessionEvent ChildStart = new("toolu_ask", "shop", "message_start",
        """
        {"type":"message_start","message":{"session_id":"c1","role":"assistant","toolsets":["leads"],"session_role":"shop/voice","model":"haiku","effort":"low"}}
        """);

    /// <summary>What a recording keeps of that start: its name and the pair it ran on, under the same call.</summary>
    private static readonly SubSessionEvent KeptStart = ChildStart with
    {
        Data = """{"type":"message_start","message":{"model":"haiku","effort":"low"}}"""
    };

    /// <summary>
    /// A tool that asks another agent, counting its runs: its child's start and a word of the child's answer go to the
    /// feed, as the delegation tools report them, and then it answers.
    /// </summary>
    private AIFunction AskShop() =>
        AIFunctionFactory.Create((string question) =>
        {
            _runs++;
            SubSessionFeed.Report(ChildStart);
            var word = ChildStart with
            {
                Type = "content_block_delta",
                Data = """{"type":"content_block_delta"}"""
            };
            SubSessionFeed.Report(word);
            return "Booked for Friday.";
        }, "AskAgent");

    /// <summary>The arguments a model would send to ask the shop this.</summary>
    private static AIFunctionArguments Question(string question) => new() { ["question"] = question };

    /// <summary>The one line the trial's index holds, as JSON.</summary>
    private JsonObject IndexLine() => JsonNode.Parse(File.ReadAllText(_folder.Trials.Single()))!.AsObject();

    /// <summary>
    /// A call that asked another agent keeps its child's start beside its answer, and only the start, holding the
    /// model and effort it ran on but never its session's id or what it loaded; the live feed still gets everything
    /// the child streamed, whole.
    /// </summary>
    [Test]
    public async Task ACallThatAskedAnAgent_KeepsItsChildsStart_AndTheLiveFeedStillGetsAll()
    {
        var live = new List<SubSessionEvent>();
        using (Flow(WebReplayMode.Record, model: false))
        using (SubSessionFeed.Observe(live.Add))
            await CallAsync(Recorded(AskShop()), "toolu_ask", Question("Friday?"));

        JsonNode? kept = IndexLine()["sub_session_starts"];
        Assert.Multiple(() =>
        {
            Assert.That(live.Select(seen => seen.Type), Is.EqualTo(new[] { "message_start", "content_block_delta" }));
            Assert.That(live[0], Is.EqualTo(ChildStart), "the feed gets the start whole");
            Assert.That(kept?.AsArray().Count, Is.EqualTo(1), "only the start is kept");
            Assert.That(kept?[0]?["tool_use_id"]?.GetValue<string>(), Is.EqualTo("toolu_ask"));
            Assert.That(kept?[0]?["data"]?.GetValue<string>(), Is.EqualTo(KeptStart.Data));
            Assert.That(kept?[0]?.ToJsonString(), Does.Not.Contain("session_id").And.Not.Contain("c1"));
        });
    }

    /// <summary>
    /// A played-back call reports its child's start to the feed again, as it was kept, under the call's id, so the
    /// parent's stream shows the pair the asked agent ran on; the asked agent itself never runs again.
    /// </summary>
    [Test]
    public async Task APlayedBackCall_ReportsItsChildsStartAgain_UnderItsCallId()
    {
        using (Flow(WebReplayMode.Record, model: false))
            await CallAsync(Recorded(AskShop()), "toolu_ask", Question("Friday?"));

        var replayed = new List<SubSessionEvent>();
        object? answer;
        using (Flow(WebReplayMode.Replay, model: true))
        using (SubSessionFeed.Observe(replayed.Add))
            answer = await CallAsync(Recorded(AskShop()), "toolu_ask", Question("Friday?"));

        Assert.Multiple(() =>
        {
            Assert.That(replayed, Is.EqualTo(new[] { KeptStart }));
            Assert.That(Json(answer), Is.EqualTo(Json("Booked for Friday.")));
            Assert.That(_runs, Is.EqualTo(1), "only the live run asked the agent");
        });
    }

    /// <summary>A call that asked no agent keeps no starts: its line holds no field for them at all.</summary>
    [Test]
    public async Task ACallThatAskedNoAgent_KeepsNoStarts()
    {
        using (Flow(WebReplayMode.Record, model: false))
            await CallAsync(Recorded(Search("3 lines")), "toolu_search", Query("payment"));

        JsonObject line = IndexLine();
        Assert.That(line.ContainsKey("sub_session_starts"), Is.False, line.ToJsonString());
    }

    /// <summary>
    /// A line written before starts were kept, the answer's hash and nothing beside it, still plays its answer, and
    /// reports no start.
    /// </summary>
    [Test]
    public async Task ARecordingWithNoStarts_StillPlays_AndReportsNone()
    {
        var key = new ToolKey("SearchDocs", "toolu_old", """{"query":"payment"}""");
        await _folder.Store.SaveAnswerAsync(Trial, ReplayAsk.Of(ReplayKind.Tool, key),
            JsonSerializer.SerializeToElement("3 lines"));

        var replayed = new List<SubSessionEvent>();
        object? answer = null;
        using (Flow(WebReplayMode.Replay, model: true))
        using (SubSessionFeed.Observe(replayed.Add))
            Assert.That(async () => answer = await CallAsync(Recorded(Search("never run")), "toolu_old",
                Query("payment")), Throws.Nothing);

        Assert.Multiple(() =>
        {
            Assert.That(Json(answer), Is.EqualTo(Json("3 lines")));
            Assert.That(replayed, Is.Empty);
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>With no store the tool comes back as it is; a tool that is only declared is never wrapped.</summary>
    [Test]
    public void WithNoStore_OrNoFunction_TheToolIsItself()
    {
        AIFunction search = Search("3 lines");
        AITool declared = AIFunctionFactory.CreateDeclaration("Rider", "A tool Rider runs.", default);

        Assert.Multiple(() =>
        {
            Assert.That(RecordedTool.Around(search, null), Is.SameAs(search));
            Assert.That(RecordedTool.Around(declared, _folder.Store), Is.SameAs(declared));
            Assert.That(RecordedTool.Around(search, _folder.Store).Name, Is.EqualTo("SearchDocs"));
        });
    }
}
