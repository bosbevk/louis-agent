using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Evals.Public.Checks;
using LouisAgent.Web.Evals.Public.Runs;

namespace LouisAgent.Web.Evals.Public.Tests.Checks;

/// <summary>
/// A run is published only once the check finds nothing in any field that a stranger shouldn't read: a key, an
/// e-mail address outside example.com, a path on someone's machine, or a person's note on a flip.
/// </summary>
public class PublishedRunCheckTests
{
    private const string Turn = "conversations[0].repeats[0].turns[0]";
    private const string FlipNote = $"{Turn}.criteria[0].flip.note";
    private static readonly DateTimeOffset Started = new(2026, 11, 23, 6, 36, 33, TimeSpan.Zero);

    /// <summary>Every string field of a run, by its path in the run's JSON.</summary>
    private static readonly string[] Fields =
    [
        "id", "eval", "agent", "agentModel.provider", "agentModel.model", "agentModel.thinking",
        "judgeModel.provider", "judgeModel.model", "judgeModel.thinking", "stoppedBecause", "replayOf", "regradeOf",
        "conversations[0].id", $"{Turn}.transcript.ask", $"{Turn}.transcript.answer", $"{Turn}.transcript.error",
        $"{Turn}.transcript.calls[0].tool", $"{Turn}.transcript.calls[0].input", $"{Turn}.transcript.calls[0].result",
        $"{Turn}.transcript.page.url", $"{Turn}.transcript.page.title", $"{Turn}.transcript.page.text",
        $"{Turn}.facts[0].text", $"{Turn}.facts[0].reason", $"{Turn}.criteria[0].text", $"{Turn}.criteria[0].reason",
        $"{Turn}.currency"
    ];

    /// <summary>Text of each kind the check must find, the ways it shows up in a run.</summary>
    private static readonly (PublishProblemKind Kind, string Text)[] Findings =
    [
        (PublishProblemKind.Key, "sk-ant-api03-AbCdEf0123456789xyzXYZ"),
        (PublishProblemKind.Key, "ghp_AbCdEf0123456789AbCdEf0123456789abcd"),
        (PublishProblemKind.Key, "Authorization: Bearer eyJhbGciOiJIUzI1NiJ9abcdef"),
        (PublishProblemKind.Key, """{"ApiKey": "la_0123456789abcdefABCDEF"}"""),
        (PublishProblemKind.Key, "Agent__ApiKey=0123456789abcdefXYZ"),
        (PublishProblemKind.Key, "github_pat_11AbCdEf0123456789xyzXYZ"),
        (PublishProblemKind.Key, "gho_AbCdEf0123456789AbCdEf"),
        (PublishProblemKind.Key, "ghu_AbCdEf0123456789AbCdEf"),
        (PublishProblemKind.Key, "ghs_AbCdEf0123456789AbCdEf"),
        (PublishProblemKind.Key, "ghr_AbCdEf0123456789AbCdEf"),
        (PublishProblemKind.Key, "ntn_0123456789AbCdEfXYZ"),
        (PublishProblemKind.Key, "secret_0123456789AbCdEfXYZ"),
        (PublishProblemKind.Key, "tvly-dev-0123456789AbCdEf"),
        (PublishProblemKind.Key, "re_0123456789AbCdEfXYZ"),
        (PublishProblemKind.Key, "AIzaSyA0123456789AbCdEfXYZ"),
        (PublishProblemKind.Key, "x-api-key: 0123456789abcdefXYZ"),
        (PublishProblemKind.Key, """{"NotionApiToken": "0123456789abcdefXYZ"}"""),
        (PublishProblemKind.Key, "GitHubToken=0123456789abcdefXYZ"),
        (PublishProblemKind.Key, "ClientSecret: 0123456789abcdefXYZ"),
        (PublishProblemKind.Key, "Site__AuditHashKey=0123456789abcdefXYZ"),
        (PublishProblemKind.Key, "VisitorSalt=0123456789abcdefXYZ"),
        (PublishProblemKind.Key, "Server=db;User Id=sa;Password=Hunter2;"),
        (PublishProblemKind.Key, "Pwd=Hunter2"),
        (PublishProblemKind.Key, "postgres://louis:Hunter2@sessions-db:5432/app"),
        (PublishProblemKind.EmailAddress, "write to louis@louis-agent.dev today"),
        (PublishProblemKind.EmailAddress, "mail someone@notexample.com"),
        (PublishProblemKind.MachinePath, @"C:\Users\louis\RiderProjects"),
        (PublishProblemKind.MachinePath, """{"path":"C:\\Users\\louis\\src"}"""),
        (PublishProblemKind.MachinePath, "/home/louis/src/README.md"),
        (PublishProblemKind.MachinePath, "/home/app/.aspnet/DataProtection-Keys"),
        (PublishProblemKind.MachinePath, "/home/skill-runner/work/x")
    ];

    /// <summary>Each field, with each kind of finding put in it.</summary>
    private static IEnumerable<TestCaseData> EachFindingInEachField() =>
        from field in Fields
        from finding in Findings
        select new TestCaseData(field, finding.Kind, finding.Text).SetArgDisplayNames(field, finding.Text);

    /// <summary>
    /// A run with keys only named, words that only look like a key's start, example.com addresses, local addresses, an
    /// address with a user but no password, a web page's own /home, a site's own places under /home and a flip with no
    /// note holds nothing to keep it back.
    /// </summary>
    [Test]
    public void ACleanRun_HasNoProblem()
    {
        Assert.That(PublishedRunCheck.FindProblems(Run()), Is.Empty);
    }

    /// <summary>Whatever field a key, an address or a machine's path is in, the check finds it there.</summary>
    [TestCaseSource(nameof(EachFindingInEachField))]
    public void AFinding_IsFoundInTheFieldItIsIn(string field, PublishProblemKind kind, string text)
    {
        var problems = PublishedRunCheck.FindProblems(Run(field, text));

        Assert.That(problems, Is.EqualTo(new[] { new PublishProblem(kind, field) }));
    }

    /// <summary>A person's note on a flip is internal words, whatever it says; the flip itself is no problem.</summary>
    [Test]
    public void AFlipsNote_IsAProblem()
    {
        var problems = PublishedRunCheck.FindProblems(Run(FlipNote, "the judge is wrong here"));

        Assert.That(problems, Is.EqualTo(new[] { new PublishProblem(PublishProblemKind.FlipNote, FlipNote) }));
    }

    /// <summary>
    /// A bare user's folder, with no path past the name, is not a machine path: its name can't be told from a site's
    /// place by its spelling, and the person's read before publishing covers a bare name.
    /// </summary>
    [Test]
    public void ABareUserFolder_IsNotAProblem()
    {
        var problems = PublishedRunCheck.FindProblems(Run($"{Turn}.transcript.answer", "/home/louis"));

        Assert.That(problems, Is.Empty);
    }

    /// <summary>Every problem in a run is handed back, never only the first.</summary>
    [Test]
    public void EveryProblem_IsHandedBack()
    {
        var run = Run($"{Turn}.transcript.answer", "louis@louis-agent.dev") with { Agent = "/home/louis/src" };

        var problems = PublishedRunCheck.FindProblems(run);

        Assert.That(problems, Is.EquivalentTo(new[]
        {
            new PublishProblem(PublishProblemKind.MachinePath, "agent"),
            new PublishProblem(PublishProblemKind.EmailAddress, $"{Turn}.transcript.answer")
        }));
    }

    /// <summary>A note with a short commit and a plain line of why holds nothing to keep it back.</summary>
    [Test]
    public void ACleanNote_HasNoProblem()
    {
        var note = new PublishedRunNote("9ac84a959", "The guide's latest run, with mail to hello@example.com.");

        Assert.That(PublishedRunCheck.FindProblems(note), Is.Empty);
    }

    /// <summary>A key, an address or a machine's path in the note is found at the note's field it is in.</summary>
    [TestCase("commit", PublishProblemKind.Key, "ghp_AbCdEf0123456789AbCdEf0123456789abcd")]
    [TestCase("commit", PublishProblemKind.EmailAddress, "louis@louis-agent.dev")]
    [TestCase("commit", PublishProblemKind.MachinePath, "/home/louis/src/README.md")]
    [TestCase("why", PublishProblemKind.Key, "ghp_AbCdEf0123456789AbCdEf0123456789abcd")]
    [TestCase("why", PublishProblemKind.EmailAddress, "louis@louis-agent.dev")]
    [TestCase("why", PublishProblemKind.MachinePath, @"C:\Users\louis\RiderProjects")]
    public void AFindingInTheNote_IsFoundInItsField(string field, PublishProblemKind kind, string text)
    {
        string At(string where, string clean) => where == field ? $"{clean} {text}" : clean;
        var note = new PublishedRunNote(At("commit", "9ac84a959"), At("why", "The guide's latest run."));

        var problems = PublishedRunCheck.FindProblems(note);

        Assert.That(problems, Is.EqualTo(new[] { new PublishProblem(kind, field) }));
    }

    /// <summary>
    /// A finished run with every string field filled, each clean but close to a finding; <paramref name="field"/>
    /// gets <paramref name="text"/> added.
    /// </summary>
    private static EvalRun Run(string? field = null, string? text = null)
    {
        string At(string where, string clean) => where == field ? $"{clean} {text}" : clean;
        string? note = field == FlipNote ? text : null;

        var call = new ToolCallTranscript(At($"{Turn}.transcript.calls[0].tool", "ReadDoc"),
            At($"{Turn}.transcript.calls[0].input", """{"path":"src/docs/README.md"} {"path":"/home/morning"}"""),
            At($"{Turn}.transcript.calls[0].result",
                "Served at http://127.0.0.1:5082/docs, see ApiKey and task-based-asynchronous-pattern-tap."));
        var page = new PageTranscript(At($"{Turn}.transcript.page.url", "https://louis-agent.dev/docs/home/start"),
            At($"{Turn}.transcript.page.title", "Start"),
            At($"{Turn}.transcript.page.text",
                """
                Keys start with sk-ant- and go as Bearer <key>. The demos are at /home/demos/2 and /home/2.
                It passes cancellationToken: cancellationToken to mongodb://sessions-mongo:27017/louis_agent.
                The code is cloned from ssh://git@github.com/x.
                """));
        var transcript = new TurnTranscript(At($"{Turn}.transcript.ask", "Who do I write to?"),
            At($"{Turn}.transcript.answer", "Mail hello@example.com or sales@shop.example.com, from the /home page."),
            [call], TimeSpan.FromSeconds(6), At($"{Turn}.transcript.error", "No error, a token was sent."), page);
        var fact = new Mark(At($"{Turn}.facts[0].text", "no-error"), true,
            At($"{Turn}.facts[0].reason", "None in Architecture_NoFileInCore_BuildsAProcessCommandLineAsOneString."));
        var criterion = new Mark(At($"{Turn}.criteria[0].text", "Names the address"), false,
            At($"{Turn}.criteria[0].reason", "It doesn't. The visitor is now on /home/top."))
        { Flip = new Flip(Started, note) };
        var turn = new TurnRun(transcript, [fact], [criterion], 0.01m, At($"{Turn}.currency", "USD"));

        var agentModel = new ResolvedModel(At("agentModel.provider", "anthropic"),
            At("agentModel.model", "claude-haiku-5-5"), At("agentModel.thinking", "low"));
        var judgeModel = new ResolvedModel(At("judgeModel.provider", "anthropic"),
            At("judgeModel.model", "claude-sonnet-5-5"), At("judgeModel.thinking", "high"));
        var conversation = new ConversationRun(At("conversations[0].id", "guide-who-to-write"), 1,
            [new RepeatRun(1, [turn])]);
        return new EvalRun(At("id", "20261123-063633-guide"), At("eval", "guide"), At("agent", "louis-agent-guide"),
            agentModel, judgeModel, RunKind.Replay, 1, Started, [conversation])
        {
            Status = RunStatus.Stopped,
            EndedAt = Started.AddSeconds(33),
            StoppedBecause = At("stoppedBecause", "Stopped from the admin."),
            ReplayOf = At("replayOf", "20261122-063633-guide"),
            RegradeOf = At("regradeOf", "20261121-063633-guide")
        };
    }
}
