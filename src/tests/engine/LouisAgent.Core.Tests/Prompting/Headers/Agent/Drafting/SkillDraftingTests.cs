using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Languages;
using LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;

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

    private static readonly JsonElement Parameters = JsonDocument.Parse(
        """{ "type": "object", "properties": { "text": { "type": "string" } }, "required": ["text"] }""").RootElement;

    private static readonly JsonElement Example = JsonDocument.Parse("""{ "text": "a b" }""").RootElement;

    /// <summary>A SKILL.md with a colon in its description and a script in a language no runner takes.</summary>
    private static readonly string Untyped = SkillFile.Replace("Counts words.", "\"Counts words: in a text.\"")
        .Replace("count.py", "count.rb");

    /// <summary>An example that leaves out the required argument and gives one the skill doesn't take.</summary>
    private static readonly JsonElement Misfit = JsonDocument.Parse("""{ "words": 2 }""").RootElement;

    private int _runs;

    private string _skills = "";

    /// <summary>Each test starts with its own skills folder and no script runs.</summary>
    [SetUp]
    public void SetUp()
    {
        _runs = 0;
        _skills = Directory.CreateTempSubdirectory("skill-drafting-").FullName;
    }

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>A proved skill is a draft, its example and answer kept beside it.</summary>
    [Test]
    public void AProvedSkill_IsADraft_WithItsExample()
    {
        var answer = Drafting(Answering("2")).Draft(DraftOf("word-count", SkillFile, "print(2)", Example));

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
        Drafting(Answering("2")).Draft(DraftOf("word-count", SkillFile, "print(2)", Example));
        string draft = Path.Combine(_skills, "drafts", "word-count");
        var before = FilesOf(draft);

        var answer = Drafting(Failing()).Draft(DraftOf("word-count", SkillFile, "exit(1)", Example));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.False);
            Assert.That(FilesOf(draft), Is.EqualTo(before));
            Assert.That(StagingIsEmpty(), Is.True);
        });
    }

    /// <summary>
    /// A draft stopped just as its example ended isn't kept either, since the chat that asked never hears of it, and
    /// the one waiting stays.
    /// </summary>
    [Test]
    public void ADraftStoppedAsItsExampleEnded_IsNotKept()
    {
        Drafting(Answering("2")).Draft(DraftOf("word-count", SkillFile, "print(2)", Example));
        var before = FilesOf(Path.Combine(_skills, "drafts", "word-count"));
        using var stop = new CancellationTokenSource();

        Assert.That(() => Drafting(Stopping(stop))
                .Draft(DraftOf("word-count", SkillFile, "print(3)", Example), stop.Token),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(FilesOf(Path.Combine(_skills, "drafts", "word-count")), Is.EqualTo(before));
        Assert.That(StagingIsEmpty(), Is.True);
    }

    /// <summary>A clean draft of a waiting one's name replaces it whole, and nothing is left in staging.</summary>
    [Test]
    public void ACleanReplacement_ReplacesTheWaitingDraft()
    {
        Drafting(Answering("2")).Draft(DraftOf("word-count", SkillFile, "print(2)", Example));

        var answer = Drafting(Answering("3")).Draft(DraftOf("word-count", SkillFile, "print(3)", Example));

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

        var answer = Drafting(run).Draft(DraftOf(name, skillFile, "print(2)", example));

        Assert.Multiple(() =>
        {
            Assert.That((answer.Succeeded, answer.Text.Contains(named)), Is.EqualTo((false, true)), answer.Text);
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", name)), Is.False);
        });
    }

    /// <summary>
    /// A draft whose header names a value with an anchor, or points at one with an alias, is refused as its file's
    /// problem, before its script runs or a person is asked.
    /// </summary>
    [TestCase("description: Counts words.", "description: &d Counts words.")]
    [TestCase("description: Counts words.", "description: *words*")]
    [TestCase("metadata:", "? &a [*a]\n: v\nmetadata:")]
    public void AnAnchorOrAnAliasInTheHeader_IsTheFilesProblem_AndNothingRunsOrIsKept(string plain, string marked)
    {
        string skillFile = SkillFile.Replace(plain, marked);

        var answer = Drafting(Counting()).Draft(DraftOf("word-count", skillFile, "print(2)", Example));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.False);
            Assert.That(ProblemLines(answer.Text), Is.EqualTo(new[] { "skillFile" }), answer.Text);
            Assert.That(answer.Text, Does.Contain("Write the value out").And.Not.Contain("isn't YAML"));
            Assert.That(_runs, Is.Zero);
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "word-count")), Is.False);
            Assert.That(StagingIsEmpty(), Is.True);
        });
    }

    /// <summary>
    /// A draft wrong in its name, its files and its example hears only of its name: the stages run in order, and a
    /// later one only once the one before found nothing.
    /// </summary>
    [Test]
    public void ProblemsInEveryStage_OnlyTheNamesAreSaid()
    {
        var draft = DraftOf("Word_Count", Untyped, "print(2)", Misfit);

        var answer = Drafting(Counting()).Draft(draft);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.False);
            Assert.That(ProblemLines(answer.Text), Is.EqualTo(new[] { "name" }), answer.Text);
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>
    /// The parameters and the example sent as text are each their field's problem, said with the name's, before
    /// anything is written or run.
    /// </summary>
    [Test]
    public void TheParametersAndTheExampleSentAsText_AreEachTheirFieldsProblem_BesideTheNames()
    {
        var asText = JsonDocument.Parse("\"{ \\\"text\\\": \\\"a b\\\" }\"").RootElement;
        var draft = new SkillDraft("Word_Count", SkillFile, asText, "print(2)", asText);

        var answer = Drafting(Counting()).Draft(draft);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.False);
            Assert.That(ProblemLines(answer.Text), Is.EqualTo(new[] { "name", "parameters", "example" }), answer.Text);
            Assert.That(answer.Text, Does.Contain("came as text"));
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>
    /// The parameters left out and the example sent as a list are each their field's problem, not an object, and the
    /// draft is answered, never thrown on.
    /// </summary>
    [Test]
    public void TheParametersLeftOutAndTheExampleAsAList_AreEachTheirFieldsProblem()
    {
        var leftOut = default(JsonElement);
        var aList = JsonDocument.Parse("""[ "a b" ]""").RootElement;
        var draft = new SkillDraft("word-count", SkillFile, leftOut, "print(2)", aList);

        var answer = Drafting(Counting()).Draft(draft);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Succeeded, Is.False);
            Assert.That(ProblemLines(answer.Text), Is.EqualTo(new[] { "parameters", "example" }), answer.Text);
            Assert.That(answer.Text, Does.Contain("isn't a JSON object"));
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>A draft wrong in its files and its example hears of every file problem at once; nothing runs.</summary>
    [Test]
    public void ProblemsInTheFiles_AreAllSaid_AndNothingRuns()
    {
        var draft = DraftOf("word-count", Untyped, "print(2)", Misfit);

        var answer = Drafting(Counting()).Draft(draft);

        Assert.Multiple(() =>
        {
            Assert.That(ProblemLines(answer.Text), Is.EqualTo(new[] { "skillFile", "skillFile" }), answer.Text);
            Assert.That(answer.Text, Does.Contain("': '").And.Contain(".rb"));
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>A draft wrong only in its example hears of all its problems at once; its script never runs.</summary>
    [Test]
    public void ProblemsInTheExample_AreAllSaid_AndTheScriptNeverRuns()
    {
        var draft = DraftOf("word-count", SkillFile, "print(2)", Misfit);

        var answer = Drafting(Counting()).Draft(draft);

        Assert.Multiple(() =>
        {
            Assert.That(ProblemLines(answer.Text), Is.EqualTo(new[] { "example", "example" }), answer.Text);
            Assert.That(answer.Text, Does.Contain("'text'").And.Contain("'words'"));
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>A name an approved skill has already is refused; that skill is changed another way.</summary>
    [Test]
    public void AnApprovedSkillsName_IsRefused()
    {
        Directory.CreateDirectory(Path.Combine(_skills, "word-count"));

        var answer = Drafting(Answering("2")).Draft(DraftOf("word-count", SkillFile, "print(2)", Example));

        Assert.That((answer.Succeeded, answer.Text.Contains("approved")), Is.EqualTo((false, true)), answer.Text);
    }

    /// <summary>
    /// A built-in skill's name is refused, so the door never has two skills of one name.
    /// </summary>
    [Test]
    public void ABuiltInSkillsName_IsRefused()
    {
        var answer = Drafting(Answering("2")).Draft(DraftOf("write-a-skill",
            SkillFile.Replace("word-count", "write-a-skill"), "print(2)", Example));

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

    /// <summary>The fields of the problems an answer lists, one to a line, in order.</summary>
    private static IEnumerable<string> ProblemLines(string answer) =>
        answer.Split('\n').Where(line => line.StartsWith("- ", StringComparison.Ordinal))
            .Select(line => line[2..line.IndexOf(':')]);

    /// <summary>A draft of this skill with the test's parameters.</summary>
    private static SkillDraft DraftOf(string name, string skillFile, string script, JsonElement example) =>
        new(name, skillFile, Parameters, script, example);

    /// <summary>A script run that counts that it ran, and ends cleanly.</summary>
    private ScriptRun Counting() =>
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled, CancellationToken _) =>
        {
            _runs++;
            notInstalled = null;
            return new ProcessRunner.Result(0, "2", false);
        };

    /// <summary>Drafting into this test's skills folder, its scripts run by this.</summary>
    private SkillDrafting Drafting(ScriptRun run) =>
        new(SkillLibrary.Read(_skills, AnsweringRunner.Of("2")), new SkillRunner(run, new HostLimits()));

    /// <summary>A script run that prints this and ends cleanly.</summary>
    private static ScriptRun Answering(string output) =>
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled, CancellationToken _) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(0, output, false);
        };

    /// <summary>A script run that ends cleanly just as its call is stopped.</summary>
    private static ScriptRun Stopping(CancellationTokenSource stop) =>
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled, CancellationToken _) =>
        {
            stop.Cancel();
            notInstalled = null;
            return new ProcessRunner.Result(0, "3", false);
        };

    /// <summary>A script run that fails.</summary>
    private static ScriptRun Failing() =>
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled, CancellationToken _) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(1, "boom", false);
        };
}
