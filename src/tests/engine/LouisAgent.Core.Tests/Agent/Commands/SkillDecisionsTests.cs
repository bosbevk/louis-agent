using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Door;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Commands;

/// <summary>
/// A skill the agent made waits for the person's decision and can't be used until it comes: approved puts it in the
/// library for every chat, only this chat keeps it for the chat that made it, rejected drops it. The typed commands
/// decide through the same operation, so a repeated decision is refused the same way by either.
/// </summary>
public class SkillDecisionsTests
{
    /// <summary>The draft every test decides about.</summary>
    private const string Draft = "line-count";

    /// <summary>What the draft says to do, which a chat reads once it may use it.</summary>
    private const string Instructions = "Give it a text.";

    /// <summary>The skills folder, a draft in it, made fresh for each test.</summary>
    private string _skills = "";

    /// <summary>Makes the skills folder with one draft in it.</summary>
    [SetUp]
    public void MakeTheSkillsFolder()
    {
        _skills = Directory.CreateTempSubdirectory("skill-decisions-").FullName;
        string path = Path.Combine(_skills, "drafts", Draft);
        Directory.CreateDirectory(Path.Combine(path, "scripts"));
        string skillFile = $"""
                            ---
                            name: {Draft}
                            description: Counts lines.
                            metadata:
                              script: scripts/run.py
                            ---
                            {Instructions}

                            """;
        File.WriteAllText(Path.Combine(path, "SKILL.md"), skillFile);
        File.WriteAllText(Path.Combine(path, "scripts", "run.py"), "print(2)");
        File.WriteAllText(Path.Combine(path, "parameters.schema.json"),
            """{ "type": "object", "properties": { "text": { "type": "string" } } }""");
    }

    /// <summary>Removes the skills folder.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>A fresh draft waits for the decision, and the door refuses it until then.</summary>
    [Test]
    public async Task AFreshDraft_WaitsForTheDecision_AndCantBeUsed()
    {
        var engine = Engine();
        var chat = engine.StartConversation();
        chat.AwaitDecision(Draft);

        string read = await ReadAsync(engine, chat);

        var waiting = new DraftDecidedHoles(Draft);
        Assert.Multiple(() =>
        {
            Assert.That(chat.DraftsAwaitingDecision, Is.EquivalentTo(new[] { Draft }));
            Assert.That(read, Does.Contain(MessageText.Format(SkillToolMessage.DraftAwaitsDecision, waiting)));
        });
    }

    /// <summary>Only this chat: the chat that made it uses it, and another chat never reaches it.</summary>
    [Test]
    public async Task OnlyThisChat_MakesItUsableHere_AndNowhereElse()
    {
        var engine = Engine();
        var chat = engine.StartConversation();
        chat.AwaitDecision(Draft);

        var receipt = await engine.DecideSkillAsync(chat, Draft, SkillDecision.ThisChatOnly, Hash());
        string mine = await ReadAsync(engine, chat);
        string theirs = await ReadAsync(engine, engine.StartConversation());

        Assert.Multiple(() =>
        {
            Assert.That(receipt.Status, Is.EqualTo(SkillDecisionStatus.Decided));
            Assert.That(chat.DraftsAwaitingDecision, Is.Empty);
            Assert.That(mine, Does.Contain(Instructions));
            Assert.That(theirs, Does.Contain($"No skill this chat may use is called {Draft}"));
        });
    }

    /// <summary>Approved: every chat may use it, and its draft is gone.</summary>
    [Test]
    public async Task Approved_PutsItInTheLibrary_ForEveryChat()
    {
        var engine = Engine();
        var chat = engine.StartConversation();
        chat.AwaitDecision(Draft);

        var receipt = await engine.DecideSkillAsync(chat, Draft, SkillDecision.Approved, Hash());
        string theirs = await ReadAsync(engine, engine.StartConversation());

        Assert.Multiple(() =>
        {
            Assert.That(receipt.Status, Is.EqualTo(SkillDecisionStatus.Decided));
            Assert.That(theirs, Does.Contain(Instructions));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", Draft)), Is.False);
        });
    }

    /// <summary>Rejected: it is dropped, and the chat that made it can't use it either.</summary>
    [Test]
    public async Task Rejected_DropsIt_AndThisChatCantUseIt()
    {
        var engine = Engine();
        var chat = engine.StartConversation();
        chat.AwaitDecision(Draft);

        var receipt = await engine.DecideSkillAsync(chat, Draft, SkillDecision.Rejected, Hash());
        string mine = await ReadAsync(engine, chat);

        Assert.Multiple(() =>
        {
            Assert.That(receipt.Status, Is.EqualTo(SkillDecisionStatus.Decided));
            Assert.That(mine, Does.Contain($"No skill this chat may use is called {Draft}"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", Draft)), Is.False);
        });
    }

    /// <summary>
    /// The typed /approve decides through the same operation as the button: the draft stops waiting, and a second
    /// decision, typed or pressed, is refused the same way.
    /// </summary>
    [Test]
    public async Task TheTypedCommand_AndTheButton_AreOneOperation()
    {
        var engine = Engine();
        var chat = engine.StartConversation();
        chat.AwaitDecision(Draft);

        await engine.HandleUserCommandAsync($"/approve {Draft} {Hash()}", null, chat);
        var pressedAfter = await engine.DecideSkillAsync(chat, Draft, SkillDecision.Rejected, Hash());
        string typedAfter = await engine.HandleUserCommandAsync($"/reject {Draft}", null, chat) ?? "";

        Assert.Multiple(() =>
        {
            Assert.That(chat.DraftsAwaitingDecision, Is.Empty);
            Assert.That(pressedAfter.Status, Is.EqualTo(SkillDecisionStatus.NoDraft));
            Assert.That(typedAfter, Is.EqualTo(pressedAfter.Reply));
        });
    }

    /// <summary>Only this chat, asked by a chat that didn't make the skill, is refused, and it keeps waiting.</summary>
    [Test]
    public async Task OnlyThisChat_FromAnotherChat_IsRefused()
    {
        var engine = Engine();
        var chat = engine.StartConversation();
        chat.AwaitDecision(Draft);

        var receipt = await engine.DecideSkillAsync(engine.StartConversation(), Draft, SkillDecision.ThisChatOnly,
            Hash());

        Assert.Multiple(() =>
        {
            Assert.That(receipt.Status, Is.EqualTo(SkillDecisionStatus.NotThisChats));
            Assert.That(chat.DraftsAwaitingDecision, Is.EquivalentTo(new[] { Draft }));
        });
    }

    /// <summary>
    /// A chat that kept one version can't keep another chat's newer draft of the name: only the chat that made the
    /// version waiting keeps it.
    /// </summary>
    [Test]
    public async Task OnlyThisChat_OnAnotherChatsNewerDraft_IsRefused()
    {
        var engine = Engine();
        var keeper = engine.StartConversation();
        keeper.AwaitDecision(Draft);
        await engine.DecideSkillAsync(keeper, Draft, SkillDecision.ThisChatOnly, Hash());
        File.WriteAllText(Path.Combine(_skills, "drafts", Draft, "scripts", "run.py"), "print(3)");
        engine.StartConversation().AwaitDecision(Draft);

        var receipt = await engine.DecideSkillAsync(keeper, Draft, SkillDecision.ThisChatOnly, Hash());

        Assert.That(receipt.Status, Is.EqualTo(SkillDecisionStatus.NotThisChats));
    }

    /// <summary>
    /// An approval or a keep for another version of the draft than the one waiting is refused as changed: nothing
    /// moves, the draft still waits, and the chat's model is told nothing.
    /// </summary>
    [TestCase(SkillDecision.Approved)]
    [TestCase(SkillDecision.ThisChatOnly)]
    public async Task ADecisionOnAnotherVersion_IsRefused_AndTheDraftWaits(SkillDecision decision)
    {
        var engine = Engine();
        var chat = engine.StartConversation();
        chat.AwaitDecision(Draft);
        string shown = Hash();
        File.WriteAllText(Path.Combine(_skills, "drafts", Draft, "scripts", "run.py"), "print(3)");

        var receipt = await engine.DecideSkillAsync(chat, Draft, decision, shown);
        string mine = await ReadAsync(engine, chat);

        Assert.Multiple(() =>
        {
            Assert.That(receipt.Status, Is.EqualTo(SkillDecisionStatus.Changed));
            Assert.That(chat.DraftsAwaitingDecision, Is.EquivalentTo(new[] { Draft }));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", Draft)), Is.True);
            Assert.That(mine, Does.Contain("waits for the person"));
        });
    }

    /// <summary>The hash of the draft on disk now, as the card that asks about it carries it.</summary>
    private string Hash() => SkillDraftHash.Of(Draft, Path.Combine(_skills, "drafts", Draft)).Value;

    /// <summary>
    /// The model reads the skill through UseSkill in this chat, and the turn's answer is what it read.
    /// </summary>
    private static async Task<string> ReadAsync(AgentEngine engine, Conversation chat) =>
        await engine.ProcessPromptAsync(chat, "read it");

    /// <summary>
    /// An engine over the skills folder whose model reads the draft, then says what it read, twice; each answer is a
    /// call of its own, since the tool loop marks a call it ran.
    /// </summary>
    private AgentEngine Engine()
    {
        var model = new FakeChatClient(
            _ => ReadsTheDraft(),
            messages => Says(messages.Last().Contents.OfType<FunctionResultContent>().Single().Result!.ToString()!),
            _ => ReadsTheDraft(),
            messages => Says(messages.Last().Contents.OfType<FunctionResultContent>().Single().Result!.ToString()!));
        var options = new AgentOptions
        {
            WorkspaceRoot = _skills,
            SkillsDirectory = _skills
        };
        return AgentEngine.CreateBuilder(SkillLoader.Load(options), model, options, new EngineLimits())
            .WithSkillsDirectory(_skills)
            .WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>The model's call to read the draft.</summary>
    private static ChatResponse ReadsTheDraft() => new(new ChatMessage(ChatRole.Assistant,
        [new FunctionCallContent("c1", "UseSkill", new Dictionary<string, object?> { ["name"] = Draft })]));

    /// <summary>The model says this.</summary>
    private static ChatResponse Says(string text) => new(new ChatMessage(ChatRole.Assistant, text));
}
