using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Testing;

namespace LouisAgent.Core.Tests.Agent.Commands;

/// <summary>
/// What a person types about skills. <c>/skills</c> lists the drafts waiting, each with its short hash and the call it
/// was proved with, and the approved skills; <c>/skills &lt;name&gt;</c> shows a draft's three files under its short
/// hash; <c>/approve</c> takes a draft by its name and that hash, and <c>/reject</c> by its name.
/// </summary>
public class SkillCommandsTests
{
    private string _skills = "";

    /// <summary>A skills folder of its own for each test, with one approved skill and one draft.</summary>
    [SetUp]
    public void MakeTheSkillsFolder()
    {
        _skills = Directory.CreateTempSubdirectory("skill-commands-").FullName;
        Skill("word-count");
        Skill(Path.Combine("drafts", "line-count"));
    }

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>
    /// The drafts waiting, each with its short hash, the command that shows it whole and its example, and the approved
    /// skills.
    /// </summary>
    [Test]
    public async Task Skills_ListsTheDrafts_WithTheirHashesAndExamples_AndTheApproved()
    {
        var engine = Engine();

        Assert.That(await engine.HandleUserCommandAsync("/skills"),
            Does.Contain("- line-count").And.Contain(await ShortAsync(engine)).And.Contain("/skills line-count")
                .And.Contain("Counts.").And.Contain("\"one two\"").And.Contain("Approved skills: word-count"));
    }

    /// <summary>
    /// /skills with a draft's name shows its SKILL.md, its parameters and its script, whole, under the short hash the
    /// card carries, so the person reads what they approve.
    /// </summary>
    [Test]
    public async Task SkillsWithAName_ShowsItsThreeFiles_UnderItsHash()
    {
        var engine = Engine();

        string? shown = await engine.HandleUserCommandAsync("/skills line-count");

        Assert.That(shown, Does.Contain(await ShortAsync(engine)).And.Contain("description: Counts.")
            .And.Contain("Give it a text.").And.Contain("\"properties\": {}").And.Contain("scripts/run.py")
            .And.Contain("print(2)"));
    }

    /// <summary>/skills with a name no draft has says so.</summary>
    [Test]
    public async Task SkillsWithAnUnknownName_SaysSo() =>
        Assert.That(await Engine().HandleUserCommandAsync("/skills char-count"),
            Is.EqualTo("No draft named 'char-count' is waiting; /skills lists the drafts."));

    /// <summary>Approving a draft with its short hash approves it, and its folder moves up.</summary>
    [Test]
    public async Task Approve_WithItsHash_ReachesTheDraft()
    {
        var engine = Engine();

        string? reply = await engine.HandleUserCommandAsync($"/approve line-count {await ShortAsync(engine)}");

        Assert.Multiple(() =>
        {
            Assert.That(reply, Does.Contain("Approved line-count"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "line-count")), Is.True);
        });
    }

    /// <summary>Approving with another version's hash is refused, and the draft still waits.</summary>
    [Test]
    public async Task Approve_WithTheWrongHash_IsRefused()
    {
        string? reply = await Engine().HandleUserCommandAsync("/approve line-count 00000000");

        Assert.Multiple(() =>
        {
            Assert.That(reply, Does.Contain("isn't the version you were asked about"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "line-count")), Is.True);
        });
    }

    /// <summary>
    /// /approve with no hash, or one too short to name one version, says how it is typed, and decides nothing.
    /// </summary>
    [TestCase("/approve line-count")]
    [TestCase("/approve line-count 4c0e81f")]
    public async Task Approve_WithNoHashOrAShortOne_SaysHowItIsTyped(string typed)
    {
        string? reply = await Engine().HandleUserCommandAsync(typed);

        Assert.Multiple(() =>
        {
            Assert.That(reply, Does.StartWith("Usage: /approve <Name> <Hash>"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "line-count")), Is.True);
        });
    }

    /// <summary>
    /// A mistyped /approve names the command it looks like and never runs it: with the right hash too, the draft waits.
    /// </summary>
    [Test]
    public async Task AMistypedApprove_LeavesTheDraftWaiting()
    {
        var engine = Engine();

        string? reply = await engine.HandleUserCommandAsync($"/aprove line-count {await ShortAsync(engine)}");

        Assert.Multiple(() =>
        {
            Assert.That(reply, Is.EqualTo("I don't know /aprove, did you mean /approve?"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "line-count")), Is.True);
            Assert.That(Directory.Exists(Path.Combine(_skills, "line-count")), Is.False);
        });
    }

    /// <summary>The short hash of the draft waiting, as the card and /skills show it.</summary>
    private static async Task<string> ShortAsync(AgentEngine engine) =>
        ShortHash.Of((await engine.DraftHashAsync("line-count"))!);

    /// <summary>Rejecting a draft deletes it.</summary>
    [Test]
    public async Task Reject_ReachesTheDraft()
    {
        string? reply = await Engine().HandleUserCommandAsync("/reject line-count");

        Assert.Multiple(() =>
        {
            Assert.That(reply, Does.Contain("Rejected line-count"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "line-count")), Is.False);
        });
    }

    /// <summary>An engine on this test's skills folder.</summary>
    private AgentEngine Engine()
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = _skills,
            SkillsDirectory = _skills
        };
        return AgentEngine.CreateBuilder(SkillLoader.Load(options), new FakeChatClient(), options, new EngineLimits())
            .WithSkillsDirectory(_skills)
            .WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>A good skill's folder, with its example.</summary>
    private void Skill(string folder)
    {
        string path = Path.Combine(_skills, folder);
        Directory.CreateDirectory(Path.Combine(path, "scripts"));
        Directory.CreateDirectory(Path.Combine(path, "examples"));
        string skillFile = $"---\nname: {Path.GetFileName(folder)}\ndescription: Counts.\n" +
                           "metadata:\n  script: scripts/run.py\n---\nGive it a text.\n";
        File.WriteAllText(Path.Combine(path, "SKILL.md"), skillFile);
        File.WriteAllText(Path.Combine(path, "scripts", "run.py"), "print(2)");
        File.WriteAllText(Path.Combine(path, "parameters.schema.json"), """{ "type": "object", "properties": {} }""");
        File.WriteAllText(Path.Combine(path, "examples", "example.json"),
            """{ "arguments": { "text": "one two" }, "answer": "2" }""");
    }
}
