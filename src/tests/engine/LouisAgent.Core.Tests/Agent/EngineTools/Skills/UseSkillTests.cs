using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.EngineTools.Skills;

/// <summary>
/// Every chat has the one door, <c>UseSkill</c>, from its first turn; its description lists the
/// approved skills, and no skill is a tool of its own, so the tools a chat sends don't grow with its skills. Inside a
/// turn the door knows the chat, so a chat reaches its own drafts and never another's.
/// </summary>
public class UseSkillTests
{
    private string _skills = "";

    /// <summary>A skills folder of its own for each test, with one approved skill.</summary>
    [SetUp]
    public void MakeTheSkillsFolder()
    {
        _skills = Directory.CreateTempSubdirectory("use-skill-").FullName;
        Skill("word-count");
    }

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>
    /// The door is in the chat's tools, listing the approved skill; the skill isn't a tool of its own.
    /// </summary>
    [Test]
    public async Task AChat_SendsTheDoor_ListingTheApprovedSkills()
    {
        var model = new FakeChatClient(_ => Say("hello"));
        var engine = Engine(model);

        await engine.ProcessPromptAsync(engine.StartConversation(), "hi");

        Assert.Multiple(() =>
        {
            Assert.That(model.ToolNamesSent[0], Does.Contain("UseSkill").And.Not.Contain("word-count"));
            Assert.That(model.ToolDescriptionsSent[0]["UseSkill"], Does.Contain("- word-count: Counts words."));
        });
    }

    /// <summary>
    /// The door's arguments are a JSON object in the schema the model reads, still left out to read the skill, with no
    /// default that says otherwise.
    /// </summary>
    [Test]
    public void TheDoorsArguments_AreAnObject_ThatMayBeLeftOut()
    {
        var method = typeof(SkillDoorTools).GetMethod(nameof(SkillDoorTools.UseSkill))!;
        var doorNeverOpened = new SkillDoorTools(() => throw new InvalidOperationException());
        var function = AIFunctionFactory.Create(method, doorNeverOpened, ToolFunctionOptions.For(method));

        var schema = function.JsonSchema;
        var arguments = schema.GetProperty("properties").GetProperty("arguments");

        Assert.Multiple(() =>
        {
            string kind = arguments.TryGetProperty("type", out var type) ? type.GetString() ?? "" : "none";
            Assert.That(kind, Is.EqualTo("object"), arguments.GetRawText());
            Assert.That(arguments.TryGetProperty("default", out _), Is.False, arguments.GetRawText());
            Assert.That(schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()),
                Is.EqualTo(new[] { "name" }));
        });
    }

    /// <summary>
    /// A skill dropped in by hand is found after a reload, listed in the next chat, and an open chat's
    /// door stays as it was sent.
    /// </summary>
    [Test]
    public async Task AReload_ListsADroppedInSkill_InTheNextChat_AndLeavesTheOpenOne()
    {
        var model = new FakeChatClient(_ => Say("ok"), _ => Say("ok"), _ => Say("ok"));
        var engine = Engine(model);
        var open = engine.StartConversation();
        await engine.ProcessPromptAsync(open, "hi");

        Skill("line-count");
        await engine.ReloadSkillsAsync();
        await engine.ProcessPromptAsync(open, "again");
        await engine.ProcessPromptAsync(engine.StartConversation(), "hi");

        Assert.Multiple(() =>
        {
            Assert.That(model.ToolDescriptionsSent[1]["UseSkill"], Does.Not.Contain("line-count"));
            Assert.That(model.ToolDescriptionsSent[2]["UseSkill"], Does.Contain("- line-count: Counts words."));
        });
    }

    /// <summary>The model's own <c>ReloadSkills</c> reads the skills folder again too.</summary>
    [Test]
    public async Task TheModelsReload_ReadsTheSkillsFolderAgain()
    {
        var reload = new FunctionCallContent("c1", "ReloadSkills", new Dictionary<string, object?>());
        var model = new FakeChatClient(
            _ => Say("ok"),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [reload])),
            _ => Say("reloaded"),
            _ => Say("ok"));
        var engine = Engine(model);

        // A first chat reads the skills folder; the skill is dropped in after, so only a reload finds it.
        await engine.ProcessPromptAsync(engine.StartConversation(), "hi");
        Skill("line-count");
        await engine.ProcessPromptAsync(engine.StartConversation(), "reload");
        await engine.ProcessPromptAsync(engine.StartConversation(), "hi");

        Assert.That(model.ToolDescriptionsSent[3]["UseSkill"], Does.Contain("- line-count: Counts words."));
    }

    /// <summary>
    /// A reload is the skills folder's alone, so the model is told it worked on any engine, with no
    /// prompt reloader to set up.
    /// </summary>
    [Test]
    public async Task TheModelsReload_SaysItWorked_WithNoPromptReloader()
    {
        var reload = new FunctionCallContent("c1", "ReloadSkills", new Dictionary<string, object?>());
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [reload])),
            _ => Say("reloaded"));
        var engine = Engine(model);

        await engine.ProcessPromptAsync(engine.StartConversation(), "reload");

        var answer = model.Requests[1].Messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single();
        Assert.That(answer.Result?.ToString(), Does.StartWith("Skills reloaded"));
    }

    /// <summary>The model reads a skill through the door by its name alone.</summary>
    [Test]
    public async Task TheDoor_ReadsASkill_ByItsName() =>
        Assert.That(await Read("word-count", engine => Task.FromResult(engine.StartConversation())),
            Does.Contain("Give it a text."));

    /// <summary>A chat reaches its own draft through the door; another chat doesn't.</summary>
    [Test]
    public async Task AChat_ReachesItsOwnDraft_AndNoOtherChatDoes()
    {
        Skill(Path.Combine("drafts", "line-count"));

        string mine = await Read("line-count", async engine =>
        {
            var chat = engine.StartConversation();
            chat.AwaitDecision("line-count");
            string? waiting = await engine.DraftHashAsync("line-count");
            await engine.DecideSkillAsync(chat, "line-count", SkillDecision.ThisChatOnly, waiting);
            return chat;
        });
        string theirs = await Read("line-count", engine => Task.FromResult(engine.StartConversation()));

        Assert.Multiple(() =>
        {
            Assert.That(mine, Does.Contain("Give it a text."));
            Assert.That(theirs, Does.Contain("No skill this chat may use is called line-count"));
        });
    }

    /// <summary>What the door answered when the model, in this chat, asked to read this skill.</summary>
    private async Task<string> Read(string name, Func<AgentEngine, Task<Conversation>> chatOf)
    {
        var call = new FunctionCallContent("c1", "UseSkill", new Dictionary<string, object?> { ["name"] = name });
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])),
            messages => Say(messages.Last().Contents.OfType<FunctionResultContent>().Single().Result!.ToString()!));
        var engine = Engine(model);

        return await engine.ProcessPromptAsync(await chatOf(engine), "read it");
    }

    /// <summary>An engine on this test's skills folder.</summary>
    private AgentEngine Engine(IChatClient model)
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = _skills,
            SkillsDirectory = _skills
        };
        return AgentEngine.CreateBuilder(SkillLoader.Load(options), model, options, new EngineLimits())
            .WithSkillsDirectory(_skills)
            .WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>The model's answer in plain text.</summary>
    private static ChatResponse Say(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>A good skill's folder.</summary>
    private void Skill(string folder)
    {
        string path = Path.Combine(_skills, folder);
        Directory.CreateDirectory(Path.Combine(path, "scripts"));
        string skillFile = $"---\nname: {Path.GetFileName(folder)}\ndescription: Counts words.\n" +
                           "metadata:\n  script: scripts/run.py\n---\nGive it a text.\n";
        File.WriteAllText(Path.Combine(path, "SKILL.md"), skillFile);
        File.WriteAllText(Path.Combine(path, "scripts", "run.py"), "print(2)");
        File.WriteAllText(Path.Combine(path, "parameters.schema.json"),
            """{ "type": "object", "properties": { "text": { "type": "string" } } }""");
    }
}
