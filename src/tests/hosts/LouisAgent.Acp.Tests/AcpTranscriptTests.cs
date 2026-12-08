using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Limits;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Tests;

/// <summary>
/// A recorded Rider conversation (a bad line, an unknown method, initialize, session/new, one prompt with a file
/// attached that the model answers with a thought, a tool call and a reply) is played through AcpServer with the
/// scripted model, and everything it writes to stdout is pinned to AcpTranscript.json, so a change inside the server
/// that changes what the client sees shows here. Session and message ids, which are new every run, are numbered; this
/// machine's temporary folder is <c>&lt;tmp&gt;</c>.
/// </summary>
public partial class AcpTranscriptTests
{
    /// <summary>The golden file the transcript is held to.</summary>
    private static readonly string GoldenFile =
        Path.Combine(TestPaths.RepoRoot, "src/tests/hosts/LouisAgent.Acp.Tests", "AcpTranscript.json");

    /// <summary>Pretty JSON, with the client's characters left as they are.</summary>
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>This test's own folder, the session's working folder.</summary>
    private string _tmp = null!;

    /// <summary>A folder with a note in it, for the prompt to attach.</summary>
    [SetUp]
    public void SetUp()
    {
        _tmp = Directory.CreateTempSubdirectory("acp-transcript-").FullName.Replace('\\', '/');
        File.WriteAllText(Path.Combine(_tmp, "notes.md"), "# Notes\n\nMelktert on Sunday.\n");
    }

    /// <summary>Removes the folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_tmp, recursive: true);

    /// <summary>The subagent's one tool in this conversation: a note by name, so the card is a "read".</summary>
    private sealed class NoteTools
    {
        /// <summary>The note's words.</summary>
        [System.ComponentModel.Description("Reads a note by name")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string ReadNote([System.ComponentModel.Description("The note's name")] string name) =>
            $"note {name}: melktert, Sunday";
    }

    /// <summary>A model that thinks, says it will look, reads the note, then answers.</summary>
    private static FakeChatClient Model() => new(
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new TextReasoningContent("The user attached a note; the tool can read it."),
            new TextContent("Let me check the note."),
            new FunctionCallContent("call_1", "ReadNote", new Dictionary<string, object?> { ["name"] = "recipe" }),
        ])),
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "The note says: melktert on Sunday.")));

    /// <summary>Plays the conversation through the server and gives back what the client saw, normalised.</summary>
    private async Task<string> TranscriptAsync()
    {
        var model = Model();
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new NoteTools()]).WithAudit(InMemoryAuditSink.Shared).Build();
        var console = new ScriptedConsole();
        var server = new AcpServer(engine, new AcpLimits(), usageInChat: false, console.Input, console.Output);
        Task run = server.RunAsync();

        console.Send("not json at all");
        await console.LinesAsync(1);
        console.Send("""{"jsonrpc":"2.0","id":1,"method":"session/nothing","params":{}}""");
        await console.LinesAsync(2);
        console.Send("""{"jsonrpc":"2.0","id":2,"method":"initialize","params":{"protocolVersion":1}}""");
        await console.LinesAsync(3);
        console.Send($$$"""{"jsonrpc":"2.0","id":3,"method":"session/new","params":{"cwd":"{{{_tmp}}}"}}""");
        var lines = await console.LinesAsync(4);
        string sessionId = JsonDocument.Parse(lines[3]).RootElement.GetProperty("result").GetProperty("sessionId")
            .GetString()!;

        console.Send($$$"""
                        {"jsonrpc":"2.0","id":4,"method":"session/prompt","params":{"sessionId":"{{{sessionId}}}","prompt":[
                          {"type":"text","text":"What does the note say?"},
                          {"type":"resource_link","uri":"file:///{{{_tmp}}}/notes.md","name":"notes.md"},
                          {"type":"resource_link","uri":"file:///{{{_tmp}}}/Open.cs","name":"Open.cs","description":"File opened in the IDE"}
                        ]}}
                        """.ReplaceLineEndings(""));
        console.End();
        await run.WaitAsync(TimeSpan.FromSeconds(30));

        // What the client saw, and what the model was asked: the attached note read in, the file open in the IDE left
        // out.
        return Normalise(console.Output.Lines, model.Requests[0].Messages.Last(m => m.Role == ChatRole.User).Text);
    }

    /// <summary>
    /// The transcript as pretty JSON, with the ids numbered by first appearance, each kind on its own, and the temp
    /// folder named.
    /// </summary>
    private string Normalise(IReadOnlyList<string> lines, string prompt)
    {
        var transcript = new Transcript([.. lines.Select(line => JsonDocument.Parse(line).RootElement)], prompt);
        string text = JsonSerializer.Serialize(transcript, Json).Replace(_tmp, "<tmp>");

        // Each id is numbered the first time it appears, counting sessions and messages apart.
        var numbers = new Dictionary<string, int>();
        var counts = new Dictionary<string, int>();
        text = RunId().Replace(text, match =>
        {
            string kind = match.Groups["kind"].Value;
            if (!numbers.TryGetValue(match.Value, out int number))
            {
                number = counts[kind] = counts.GetValueOrDefault(kind) + 1;
                numbers[match.Value] = number;
            }

            return $"{kind}_{number}";
        });

        return $"{text.ReplaceLineEndings("\n")}\n";
    }

    /// <summary>
    /// A session's or a message's id, new every run: matches <c>sess_0123456789abcdef0123456789abcdef</c>, not
    /// <c>sess_12</c>.
    /// </summary>
    [GeneratedRegex("(?<kind>sess|msg)_[0-9a-f]{32}")]
    private static partial Regex RunId();

    /// <summary>What the golden file holds: every line the client was sent, and what the model was asked.</summary>
    private sealed record Transcript(
        [property: JsonPropertyName("client")] List<JsonElement> Client,
        [property: JsonPropertyName("prompt")] string Prompt);

    /// <summary>What Rider sees is what the golden file holds.</summary>
    [Test]
    public async Task WhatRiderSees_MatchesTheGoldenFile()
    {
        string actual = await TranscriptAsync();
        if (Environment.GetEnvironmentVariable("LOUIS_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(GoldenFile, actual);
            Assert.Pass($"Wrote {GoldenFile}; review its diff before committing.");
        }

        Assert.That(File.Exists(GoldenFile), $"No golden file; run with LOUIS_UPDATE_GOLDEN=1 to write {GoldenFile}.");
        string expected = File.ReadAllText(GoldenFile).ReplaceLineEndings("\n");
        Assert.That(actual, Is.EqualTo(expected),
            "What the ACP client sees changed; if intended, rerun with LOUIS_UPDATE_GOLDEN=1 and review the diff.");
    }
}
