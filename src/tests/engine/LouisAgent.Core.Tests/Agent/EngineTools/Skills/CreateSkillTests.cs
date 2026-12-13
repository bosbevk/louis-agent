using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Audit.Authority;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Languages;
using Microsoft.Extensions.AI;
using LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;

namespace LouisAgent.Core.Tests.Agent.EngineTools.Skills;

/// <summary>
/// <c>CreateSkill</c>, the model's tool that makes a skill: it drafts it, proved by its example, and
/// the chat whose turn is running notes the draft as its own, so it can use it at once and no other chat can.
/// </summary>
public class CreateSkillTests
{
    private const string SkillFile =
        "---\nname: word-count\ndescription: Counts words.\nmetadata:\n  script: scripts/count.py\n---\n# Count\n";

    private static readonly JsonElement Parameters = JsonDocument.Parse(
        """{ "type": "object", "properties": { "text": { "type": "string" } }, "required": ["text"] }""").RootElement;

    private static readonly JsonElement Example = JsonDocument.Parse("""{ "text": "a b" }""").RootElement;

    /// <summary>What the test's turn runs under: an agent of its own, with no policy and no person's answer.</summary>
    private static readonly TurnAuthority Authority = TurnAuthority.Of("skill-maker", policy: null, answers: []);

    private string _skills = "";

    /// <summary>A skills folder of its own for each test.</summary>
    [SetUp]
    public void MakeTheSkillsFolder() => _skills = Directory.CreateTempSubdirectory("create-skill-").FullName;

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>
    /// A proved skill is drafted, and the chat whose turn is running notes it as its own, waiting for the person's
    /// decision.
    /// </summary>
    [Test]
    public async Task AProvedSkill_IsDrafted_AsThisChats_AndWaits()
    {
        var chat = new Conversation([]);
        using var turn = TurnTools.Begin([], chat, Authority);

        var draft = new SkillDraft("word-count", SkillFile, Parameters, "print(2)", Example);

        string reply = await Tools().CreateSkill(draft);

        Assert.Multiple(() =>
        {
            Assert.That(reply, Does.Contain("word-count is drafted"));
            Assert.That(chat.DraftsAwaitingDecision, Does.Contain("word-count"));
        });
    }

    /// <summary>A skill that isn't proved is noted nowhere.</summary>
    [Test]
    public async Task ASkillNotProved_IsNotNoted()
    {
        var chat = new Conversation([]);
        using var turn = TurnTools.Begin([], chat, Authority);

        var misnamed = new SkillDraft("Word Count", SkillFile, Parameters, "print(2)", Example);

        await Tools().CreateSkill(misnamed);

        Assert.Multiple(() =>
        {
            Assert.That(chat.DraftsAwaitingDecision, Is.Empty);
            Assert.That(chat.Drafts, Is.Empty);
        });
    }

    /// <summary>
    /// The model fills one value, <c>draft</c>, the five fields of a skill inside it, each with the description that
    /// says what to write in it.
    /// </summary>
    [Test]
    public void TheToolsSchema_IsOneDraft_HoldingItsFiveFields()
    {
        var method = typeof(SkillMakingTools).GetMethod(nameof(SkillMakingTools.CreateSkill))!;
        var function = AIFunctionFactory.Create(method, Tools(), ToolFunctionOptions.For(method));

        var schema = function.JsonSchema;
        var draft = schema.GetProperty("properties").GetProperty("draft");
        var fields = draft.GetProperty("properties");

        Assert.Multiple(() =>
        {
            Assert.That(schema.GetProperty("properties").EnumerateObject().Select(p => p.Name),
                Is.EqualTo(new[] { "draft" }));
            Assert.That(schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()),
                Is.EqualTo(new[] { "draft" }));
            Assert.That(fields.EnumerateObject().Select(p => p.Name),
                Is.EqualTo(new[] { "name", "skillFile", "parameters", "script", "example" }));
            Assert.That(fields.GetProperty("name").GetProperty("description").GetString(),
                Does.StartWith("The skill's name: lowercase letters"));
            Assert.That(fields.GetProperty("skillFile").GetProperty("description").GetString(),
                Does.StartWith("The SKILL.md: YAML front matter"));
            Assert.That(fields.GetProperty("parameters").GetProperty("description").GetString(),
                Does.StartWith("The parameters, a JSON Schema object"));
            Assert.That(fields.GetProperty("script").GetProperty("description").GetString(),
                Does.StartWith("The script, written to the path"));
            Assert.That(fields.GetProperty("example").GetProperty("description").GetString(),
                Does.StartWith("One example call's arguments"));
        });
    }

    /// <summary>The parameters and the example are JSON objects, and the schema the model reads says so.</summary>
    [Test]
    public void TheParametersAndTheExample_AreObjectsInTheSchema()
    {
        var method = typeof(SkillMakingTools).GetMethod(nameof(SkillMakingTools.CreateSkill))!;
        var function = AIFunctionFactory.Create(method, Tools(), ToolFunctionOptions.For(method));

        var fields = function.JsonSchema.GetProperty("properties").GetProperty("draft").GetProperty("properties");

        Assert.Multiple(() =>
        {
            Assert.That(TypeOf(fields.GetProperty("parameters")), Is.EqualTo("object"));
            Assert.That(TypeOf(fields.GetProperty("example")), Is.EqualTo("object"));
        });
    }

    /// <summary>A marked JSON value with no description is an object too, and an unmarked one stays open.</summary>
    [Test]
    public void AMarkedValueWithNoDescription_IsAnObject_AndAnUnmarkedOneIsNot()
    {
        var method = typeof(MarkedTools).GetMethod(nameof(MarkedTools.Take))!;
        var function = AIFunctionFactory.Create(method, new MarkedTools(), ToolFunctionOptions.For(method));

        var fields = function.JsonSchema.GetProperty("properties").GetProperty("value").GetProperty("properties");

        Assert.Multiple(() =>
        {
            Assert.That(TypeOf(fields.GetProperty("typed")), Is.EqualTo("object"));
            Assert.That(TypeOf(fields.GetProperty("open")), Is.EqualTo("none"));
        });
    }

    /// <summary>A value with one JSON value marked as an object and one not, neither described.</summary>
    internal sealed record MarkedValue([property: JsonObjectValue] JsonElement Typed, JsonElement Open);

    /// <summary>A tool that takes the marked value.</summary>
    internal sealed class MarkedTools
    {
        /// <summary>Takes it.</summary>
        [System.ComponentModel.Description("Takes a value.")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Take(MarkedValue value) => "taken";
    }

    /// <summary>The type a schema names, or none when it names none, as the boolean schema true doesn't.</summary>
    private static string TypeOf(JsonElement schema) =>
        schema.ValueKind == JsonValueKind.Object && schema.TryGetProperty("type", out var type)
            ? type.GetRawText().Trim('"')
            : "none";

    /// <summary>The draft the model writes as JSON, its fields by the schema's names, reaches the tool whole.</summary>
    [Test]
    public async Task TheModelsJson_IsTheDraft()
    {
        var method = typeof(SkillMakingTools).GetMethod(nameof(SkillMakingTools.CreateSkill))!;
        var function = AIFunctionFactory.Create(method, Tools(), ToolFunctionOptions.For(method));
        var draft = new SkillDraft("word-count", SkillFile, Parameters, "print(2)", Example);
        var arguments = new AIFunctionArguments
        {
            ["draft"] = JsonSerializer.SerializeToElement(draft, JsonSerializerOptions.Web)
        };

        var reply = await function.InvokeAsync(arguments);

        Assert.That(reply?.ToString(), Does.Contain("word-count is drafted"));
    }

    /// <summary>The tool over this test's skills folder, every script answering 2.</summary>
    private SkillMakingTools Tools()
    {
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        return new SkillMakingTools(() => library);
    }
}
