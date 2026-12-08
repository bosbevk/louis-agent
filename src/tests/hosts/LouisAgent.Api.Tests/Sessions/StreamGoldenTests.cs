using LouisAgent.Abstractions.Tools;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Toolsets;
using System.Net.ServerSentEvents;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Api.Tests.Sessions.Skills;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream;
using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;
using LouisAgent.Core.Prompting.Providers;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// One scripted turn of each kind (a model's thinking, text and tool call, a sub-session's event, a command reply, a
/// skill drafted, a cancel and an error, with usage on the turns that call the model, and a failure with a text block
/// open) is written
/// through the endpoint's own SseFormatter, from TurnStream.StreamTurnAsync, and pinned to StreamGolden.sse byte for
/// byte, so a change to how the stream is written that moves a byte shows here. Regenerate with LOUIS_UPDATE_GOLDEN=1.
/// </summary>
public class StreamGoldenTests
{
    /// <summary>The golden file the stream is held to.</summary>
    private static readonly string GoldenFile = Path.Combine(TestPaths.RepoRoot,
        "src/tests/hosts/LouisAgent.Api.Tests",
        "Sessions", "StreamGolden.sse");

    /// <summary>The one tool of the scripted turns: a note by name, as the ACP transcript's tool is.</summary>
    private sealed class NoteTools
    {
        /// <summary>The note's words.</summary>
        [System.ComponentModel.Description("Reads a note by name")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string ReadNote([System.ComponentModel.Description("The note's name")] string name) =>
            $"note {name}: melktert, Sunday";
    }

    /// <summary>
    /// A model whose second request streams some text and then fails, as a dropped connection does, so the turn fails
    /// with its text block open. The first request is answered by the scripted client.
    /// </summary>
    private sealed class DropsAfterText(IChatClient first) : IChatClient
    {
        /// <summary>How many streams were asked for.</summary>
        private int _streams;

        /// <summary>The first model's answer.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            first.GetResponseAsync(messages, options, cancellationToken);

        /// <summary>The first stream as the first model streams it; the second some text, then the drop.</summary>
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (++_streams == 1)
            {
                await foreach (var update in first.GetStreamingResponseAsync(messages, options, cancellationToken))
                    yield return update;
                yield break;
            }

            yield return new ChatResponseUpdate(ChatRole.Assistant, [new TextContent("Checking the second note")]);
            throw new InvalidOperationException("the connection dropped");
        }

        /// <summary>No services.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Holds nothing to let go of.</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>The bytes a client gets are the golden file's.</summary>
    [Test]
    public async Task TheStreamMatchesItsGolden()
    {
        byte[] written = await WrittenAsync(await ScriptedAsync());

        if (Environment.GetEnvironmentVariable("LOUIS_UPDATE_GOLDEN") == "1")
            await File.WriteAllBytesAsync(GoldenFile, written);
        Assert.That(written, Is.EqualTo(await File.ReadAllBytesAsync(GoldenFile)));
    }

    /// <summary>The golden file read back through the stream's reader gives the same events, in order.</summary>
    [Test]
    public async Task TheGoldenReadBackThroughTheReaderGivesTheEventsInOrder()
    {
        var written = await ScriptedAsync();

        var read = new List<SessionEvent>();
        await using (var stream = File.OpenRead(GoldenFile))
            await foreach (var streamEvent in SessionStreamReader.ReadAsync(stream, CancellationToken.None))
                read.Add(streamEvent);

        Assert.That(read.Select(e => e.Type), Is.EqualTo(written.Select(w => w.EventType)));
        Assert.That(read.Select(e => e.Data.GetRawText()), Is.EqualTo(written.Select(w => w.Data)));
    }

    /// <summary>Every event of the scripted turns, in the order they were written.</summary>
    private static async Task<List<SseItem<string>>> ScriptedAsync()
    {
        var events = new List<SseItem<string>>();

        // A turn that thinks, says something, calls a tool and answers; both requests carry their usage.
        events.AddRange(await TurnAsync(_ => new FakeChatClient(
                _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [
                    new TextReasoningContent("The user attached a note; the tool can read it."),
                    new TextContent("Let me check the note."),
                    new FunctionCallContent("call_1", "ReadNote",
                        new Dictionary<string, object?> { ["name"] = "recipe" }),
                    Usage(120, 20),
                ])),
                _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                    [new TextContent("The note says: melktert on Sunday."), Usage(150, 12)]))),
            "Read the recipe note.", toolsets: [new NoteTools()]));

        // A sub-session's event, as the subagent's stream reached the chat while its call ran.
        events.Add(StreamFormats.Create(StreamFormat.Claude, "sess_golden", [TestToolset.Web.Wire()], null).SubSession(
            new SubSessionEvent("call_sub", "puls", "message_start",
                """{"type":"message_start","message":{"session_id":"sess_peer","role":"assistant","toolsets":["web"]}}""")));

        // A command is answered without the model.
        events.AddRange(await TurnAsync(_ => new FakeChatClient(), "/skills"));

        // A turn that drafts a skill ends with its event: its name, what it does and the hash of the version drafted.
        string skills = Directory.CreateTempSubdirectory("stream-golden-").FullName;
        try
        {
            DraftedLineCount.WriteInto(skills);
            var draft = new FunctionCallContent("call_3", "Draft");
            events.AddRange(await TurnAsync(_ => new FakeChatClient(
                    _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [draft])),
                    _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Made line-count."))),
                "Make a skill.", toolsets: [new DraftedLineCount.Tools()], skillsDirectory: skills));
        }
        finally
        {
            Directory.Delete(skills, recursive: true);
        }

        // A turn cancelled while the model answers: the request is cut off, as a cancelled HTTP call is, and the stop
        // says so.
        events.AddRange(await TurnAsync(cancel => new FakeChatClient(_ =>
        {
            cancel();
            throw new OperationCanceledException();
        }), "Cancel me."));

        // A turn that fails on its second request, with a text block open: the block closes, then the error, with the
        // usage of the request that answered before it.
        events.AddRange(await TurnAsync(_ => new DropsAfterText(new FakeChatClient(_ =>
            new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [
                new FunctionCallContent("call_2", "ReadNote", new Dictionary<string, object?> { ["name"] = "recipe" }),
                Usage(80, 5),
            ])))), "Fail, please.", toolsets: [new NoteTools()]));

        return events;
    }

    /// <summary>
    /// One turn, started as the endpoint starts it, on an engine that records its usage to a sink without prices, so
    /// the usage in the bytes doesn't depend on the price table. The model is built from a cancel action for this turn,
    /// so a script can cancel the turn it is answering.
    /// </summary>
    private static async Task<List<SseItem<string>>> TurnAsync(Func<Action, IChatClient> model, string prompt,
        IEnumerable<object>? toolsets = null, string? skillsDirectory = null)
    {
        CancellationTokenSource? active = null;
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), model(() => active!.Cancel()),
                TestPaths.Agent(), new EngineLimits())
            .WithToolsets(toolsets?.ToList() ?? []).WithSkillsDirectory(skillsDirectory).WithUsage(new ListUsageSink())
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var session = new AgentSession("sess_golden", engine, [TestToolset.Web.Wire()], 0, UsageTags.None,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
        Assert.That(session.TryStartTurn(CancellationToken.None, out active), Is.True);

        var events = new List<SseItem<string>>();
        await foreach (var item in TurnStream.StreamTurnAsync(engine, session, prompt, active!)) events.Add(item);
        return events;
    }

    /// <summary>
    /// A request's usage, as a provider reports it in its stream: unpriced, so no price table is read.
    /// </summary>
    private static UsageContent Usage(long input, long output) => new(new Microsoft.Extensions.AI.UsageDetails
    {
        InputTokenCount = input,
        OutputTokenCount = output,
    });

    /// <summary>
    /// The bytes a client gets: the endpoint writes its events with SseFormatter, so the golden is written that way
    /// too.
    /// </summary>
    private static async Task<byte[]> WrittenAsync(IEnumerable<SseItem<string>> events)
    {
        using var stream = new MemoryStream();
        await SseFormatter.WriteAsync(AsAsync(events), stream, CancellationToken.None);
        return stream.ToArray();
    }

    /// <summary>The events as the stream the formatter takes.</summary>
    private static async IAsyncEnumerable<SseItem<string>> AsAsync(IEnumerable<SseItem<string>> events)
    {
        foreach (var item in events) yield return item;
        await Task.CompletedTask;
    }
}
