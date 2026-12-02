using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Languages;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Drafting;

/// <summary>
/// A skill the agent makes is kept as a draft only once it is proved: its files read back as a skill, its
/// example fits its parameters, and the example runs. Anything short of that leaves nothing on disk and says what to
/// fix, as a skill library keeps a skill only after a check confirms it works.
/// </summary>
public class SkillDraftingTests
{
    private const string SkillFile =
        "---\nname: word-count\ndescription: Counts words.\nmetadata:\n  script: scripts/count.py\n---\n# Count\n";

    private const string Parameters =
        """{ "type": "object", "properties": { "text": { "type": "string" } }, "required": ["text"] }""";

    private static readonly JsonElement Example = JsonDocument.Parse("""{ "text": "a b" }""").RootElement;

    private string _skills = "";

    /// <summary>A skills folder of its own for each test.</summary>
    [SetUp]
    public void MakeTheSkillsFolder() => _skills = Directory.CreateTempSubdirectory("skill-drafting-").FullName;

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>A proved skill is a draft, its example and answer kept beside it.</summary>
    [Test]
    public void AProvedSkill_IsADraft_WithItsExample()
    {
        var answer = Drafting(Answering("2")).Draft("word-count", SkillFile, Parameters, "print(2)", Example);

        string draft = Path.Combine(_skills, "drafts", "word-count");
        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.True, answer.Text);
            Assert.That(File.ReadAllText(Path.Combine(draft, "scripts", "count.py")), Is.EqualTo("print(2)"));
            Assert.That(File.ReadAllText(Path.Combine(draft, "examples", "example.json")),
                Does.Contain("\"a b\"").And.Contain("\"2\""));
        });
    }

    /// <summary>
    /// A draft that fails while one of its name waits leaves the waiting draft exactly as it was, since a draft is
    /// proved aside and only a clean one is published.
    /// </summary>
    [Test]
    public void AFailedReplacement_LeavesTheWaitingDraft()
    {
        Drafting(Answering("2")).Draft("word-count", SkillFile, Parameters, "print(2)", Example);
        string draft = Path.Combine(_skills, "drafts", "word-count");
        var before = FilesOf(draft);

        var answer = Drafting(Failing()).Draft("word-count", SkillFile, Parameters, "exit(1)", Example);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.False);
            Assert.That(FilesOf(draft), Is.EqualTo(before));
            Assert.That(StagingIsEmpty(), Is.True);
        });
    }

    /// <summary>A clean draft of a waiting one's name replaces it whole, and nothing is left in staging.</summary>
    [Test]
    public void ACleanReplacement_ReplacesTheWaitingDraft()
    {
        Drafting(Answering("2")).Draft("word-count", SkillFile, Parameters, "print(2)", Example);

        var answer = Drafting(Answering("3")).Draft("word-count", SkillFile, Parameters, "print(3)", Example);

        string draft = Path.Combine(_skills, "drafts", "word-count");
        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.True, answer.Text);
            Assert.That(File.ReadAllText(Path.Combine(draft, "scripts", "count.py")), Is.EqualTo("print(3)"));
            Assert.That(StagingIsEmpty(), Is.True);
        });
    }

    /// <summary>A skill short of proved is refused with what to fix, and nothing of it is kept.</summary>
    [TestCase("bad name", "Word Count", "word-count")]
    [TestCase("bad file", "word-count", "toolset")]
    [TestCase("example misfits", "word-count", "'text'")]
    [TestCase("example fails", "word-count", "[Exit Code 1]")]
    public void ASkillShortOfProved_IsRefused_AndNothingIsKept(string fault, string name, string named)
    {
        string skillFile = fault == "bad file" ? SkillFile.Replace("metadata:", "toolset: x\nmetadata:") : SkillFile;
        var example = fault == "example misfits" ? JsonDocument.Parse("{}").RootElement : Example;
        var run = fault == "example fails" ? Failing() : Answering("2");

        var answer = Drafting(run).Draft(name, skillFile, Parameters, "print(2)", example);

        Assert.Multiple(() =>
        {
            Assert.That((answer.Succeeded, answer.Text.Contains(named)), Is.EqualTo((false, true)), answer.Text);
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", name)), Is.False);
        });
    }

    /// <summary>A name an approved skill has already is refused; that skill is changed another way.</summary>
    [Test]
    public void AnApprovedSkillsName_IsRefused()
    {
        Directory.CreateDirectory(Path.Combine(_skills, "word-count"));

        var answer = Drafting(Answering("2")).Draft("word-count", SkillFile, Parameters, "print(2)", Example);

        Assert.That((answer.Succeeded, answer.Text.Contains("approved")), Is.EqualTo((false, true)), answer.Text);
    }

    /// <summary>
    /// A built-in skill's name is refused, so the door never has two skills of one name.
    /// </summary>
    [Test]
    public void ABuiltInSkillsName_IsRefused()
    {
        var answer = Drafting(Answering("2")).Draft("write-a-skill", SkillFile.Replace("word-count", "write-a-skill"),
            Parameters, "print(2)", Example);

        Assert.That((answer.Succeeded, answer.Text.Contains("built-in")), Is.EqualTo((false, true)), answer.Text);
    }

    /// <summary>Every file of a folder, by its path inside it, with its bytes.</summary>
    private static Dictionary<string, string> FilesOf(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(file => Path.GetRelativePath(folder, file),
                file => Convert.ToBase64String(File.ReadAllBytes(file)));

    /// <summary>Nothing is left where drafts are proved.</summary>
    private bool StagingIsEmpty()
    {
        string staging = Path.Combine(_skills, "drafts", ".staging");
        return !Directory.Exists(staging) || !Directory.EnumerateFileSystemEntries(staging).Any();
    }

    /// <summary>Drafting into this test's skills folder, its scripts run by this.</summary>
    private SkillDrafting Drafting(ScriptRun run) => new(_skills, new SkillRunner(run, new HostLimits()));

    /// <summary>A script run that prints this and ends cleanly.</summary>
    private static ScriptRun Answering(string output) =>
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(0, output, false);
        };

    /// <summary>A script run that fails.</summary>
    private static ScriptRun Failing() =>
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(1, "boom", false);
        };
}
