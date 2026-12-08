using LouisAgent.Core.Web;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.Core.Agent.Toolsets;
using System.Text.Encodings.Web;
using System.Text.Json;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns.Guards;
using LouisAgent.Core.Config;
using Microsoft.Extensions.AI;

namespace LouisAgent.Coding.Tests.Golden;

/// <summary>
/// What the model is sent never changes by accident. The tools (names, descriptions, schemas, in order), the system
/// prompt and the engine's fixed texts are compared with a committed golden file. A deliberate change regenerates it:
/// set LOUIS_UPDATE_GOLDEN=1, run this test, review the file's diff, commit it.
/// </summary>
public class ModelRequestSnapshotTests
{
    /// <summary>The golden file what the model is sent is held to.</summary>
    private static readonly string GoldenFile =
        Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/tests/LouisAgent.Coding.Catalog.Tests/Golden",
            "ModelRequestSnapshot.json");

    /// <summary>Pretty JSON, with the texts' characters left as they are.</summary>
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>This test's own skills folder, also its workspace.</summary>
    private string _skillsDir = null!;

    /// <summary>Each test gets an empty skills folder of its own.</summary>
    [SetUp]
    public void SetUp()
    {
        _skillsDir = Directory.CreateTempSubdirectory("model-request-").FullName;
    }

    /// <summary>The folder goes when the test is done.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_skillsDir, recursive: true);

    /// <summary>The coding agent's engine with every toolset loaded, with or without tool support.</summary>
    private AgentEngine Engine(bool supportsTools = true)
    {
        // The settings every toolset needs, so all of them load.
        var options = new AgentOptions
        {
            WorkspaceRoot = _skillsDir,
            DefaultVoice = CodingPrompts.Catalog.DefaultVoice,
            SkillsDirectory = _skillsDir,
            RatesUrl = null,
            // The agents toolset needs a peer; AskAgent asks lookup agents too, so no model map is needed for it.
            AgentPeers = new Dictionary<string, Uri> { ["coder"] = new("http://coder.test/") },
            // A browser for the web toolset's renderer; building the engine connects to nothing.
            BrowserUrl = "http://browser.test:9222",
        };
        // Every toolset, since an engine has only what it's given, in the catalogue's order, which is the file's.
        var limits = new EngineLimits();
        var context = new ToolsetContext(options, WebAccess.Create(options, null, limits.Web), limits);
        var toolsets = CodingPrompts.Catalog.Resolve(CodingPrompts.Catalog.Toolsets.Select(t => t.Name), context);
        return AgentEngine.CreateBuilder(SkillLoader.Load(options, toolsets), new FakeChatClient(), options, limits)
            .WithSupportsTools(supportsTools)
            .WithToolsets(ToolsetCatalog.BuildTools(toolsets, context))
            .WithSelfExtension(true)
            .WithSkillsDirectory(_skillsDir)
            .WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>
    /// What the model sees, with this machine's temporary folder replaced so the file is the same everywhere.
    /// </summary>
    private string Snapshot()
    {
        AgentEngine engine = Engine();
        var snapshot = new ModelRequest(
            [.. engine.Tools.OfType<AIFunction>().Select(SnapshotTool.Of)],
            engine.SkillDocumentation,
            [.. Engine(supportsTools: false).StartConversation().Messages.Select(SnapshotMessage.Of)],
            ToolCallGuards.TruncatedCallMessage,
            TurnRunner.ContinueAfterCutOffMessage);
        string json = JsonSerializer.Serialize(snapshot, Json)
            .Replace(JsonEncodedText.Encode(_skillsDir).ToString(), "<skills>")
            .Replace(_skillsDir, "<skills>")
            .ReplaceLineEndings("\n");
        return $"{json}\n";
    }

    /// <summary>
    /// What the golden file holds: the tools, the system prompt, a no-tools chat's opening and two texts.
    /// </summary>
    private sealed record ModelRequest(
        List<SnapshotTool> Tools,
        string SystemPrompt,
        List<SnapshotMessage> NoToolsHistory,
        string TruncatedCallMessage,
        string ContinueAfterCutOffMessage);

    /// <summary>A tool as the model reads it: its name, its description and its parameters.</summary>
    private sealed record SnapshotTool(string Name, string Description, JsonElement Schema)
    {
        /// <summary>The tool's three parts, its schema parsed so the file shows it as JSON.</summary>
        public static SnapshotTool Of(AIFunction tool) =>
            new(tool.Name, tool.Description, JsonDocument.Parse(tool.JsonSchema.GetRawText()).RootElement);
    }

    /// <summary>A message of the chat's opening: who says it and what.</summary>
    private sealed record SnapshotMessage(string Role, string Text)
    {
        /// <summary>The message's role and words.</summary>
        public static SnapshotMessage Of(ChatMessage message) => new(message.Role.Value, message.Text);
    }

    /// <summary>What the model is sent matches the golden file.</summary>
    [Test]
    public void WhatTheModelSees_MatchesTheGoldenFile()
    {
        string actual = Snapshot();
        if (Environment.GetEnvironmentVariable("LOUIS_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(GoldenFile, actual);
            Assert.Pass($"Wrote {GoldenFile}; review its diff before committing.");
        }

        Assert.That(File.Exists(GoldenFile), $"No golden file; run with LOUIS_UPDATE_GOLDEN=1 to write {GoldenFile}.");
        string expected = File.ReadAllText(GoldenFile).ReplaceLineEndings("\n");
        Assert.That(actual, Is.EqualTo(expected),
            "What the model is sent changed. If that is intended, rerun with LOUIS_UPDATE_GOLDEN=1 and review the " +
            "diff.");
    }

    /// <summary>
    /// Two engines in two folders give the same snapshot, so nothing in it depends on the machine or run.
    /// </summary>
    [Test]
    public void TheSnapshot_IsTheSameOnEveryBuild()
    {
        // Two engines in two temporary folders give one snapshot: nothing machine- or run-specific is left in it.
        string first = Snapshot();
        TearDown();
        SetUp();

        Assert.That(Snapshot(), Is.EqualTo(first));
    }
}
