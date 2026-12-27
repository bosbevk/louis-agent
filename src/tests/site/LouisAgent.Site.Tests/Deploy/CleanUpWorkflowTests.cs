namespace LouisAgent.Site.Tests.Deploy;

/// <summary>
/// Holds the GitHub workflow that clears the sites' old images out of the registry: only a release of main or the
/// button starts it, and it deletes only when the repository variable says exactly so.
/// </summary>
/// <remarks>Plain string checks on the files' lines, no regex (ADR 0057).</remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
public class CleanUpWorkflowTests
{
    /// <summary>How a step's first line starts, at the depth steps stand in both workflows.</summary>
    private const string StepStart = "      - ";

    /// <summary>The condition of a step that runs only when the variable asks for something.</summary>
    private const string WhenAsked = "if: steps.asked.outputs.asked != ''";

    /// <summary>The condition of the second site's step: after a failure too, but never without a sign-in.</summary>
    private const string WhenSignedIn = "if: ${{ !cancelled() && steps.sign-in.outcome == 'success' }}";

    private static readonly string WorkflowPath =
        Path.Combine(TestPaths.RepoRoot, ".github/workflows/clean-up-images.yml");

    private static readonly string ReleasePath =
        Path.Combine(TestPaths.RepoRoot, ".github/workflows/deploy-sites.yml");

    /// <summary>A workflow's lines, comments and blank ones left out; none when the file is gone.</summary>
    private static string[] ReadLines(string path) => File.Exists(path)
        ? [.. File.ReadAllLines(path).Where(line => line.Trim() is { Length: > 0 } text && !text.StartsWith('#'))]
        : [];

    /// <summary>The lines that stand further in than the header, right under it, without their indent.</summary>
    private static string[] ReadBlock(string path, string header)
    {
        int depth = header.Length - header.TrimStart().Length;
        return
        [
            .. ReadLines(path)
                .SkipWhile(line => line != header)
                .Skip(1)
                .TakeWhile(line => line.Length - line.TrimStart().Length > depth)
                .Select(line => line.Trim())
        ];
    }

    /// <summary>A workflow's steps in order, each as its lines.</summary>
    private static List<string[]> ReadSteps(string path)
    {
        var steps = new List<List<string>>();
        foreach (var line in ReadLines(path).SkipWhile(line => line != "    steps:").Skip(1))
        {
            if (line.StartsWith(StepStart, StringComparison.Ordinal)) steps.Add([line[StepStart.Length..]]);
            else if (steps.Count > 0) steps[^1].Add(line.Trim());
        }

        return [.. steps.Select(step => step.ToArray())];
    }

    /// <summary>The first step with a line that holds the mark, or no lines.</summary>
    private static string[] FindStep(string path, string mark) =>
        ReadSteps(path).FirstOrDefault(step => step.Any(line => line.Contains(mark, StringComparison.Ordinal))) ?? [];

    /// <summary>The step that cleans up one app's images.</summary>
    private static string[] FindSite(string app) => FindStep(WorkflowPath, $"-App {app} ");

    /// <summary>The job's condition as its ways in, each the terms that must all hold.</summary>
    private static string[][] ReadWaysIn() =>
    [
        .. string.Join(' ', ReadBlock(WorkflowPath, "    if: >-"))
            .Split("||", StringSplitOptions.RemoveEmptyEntries)
            .Select(way => way.Split("&&").Select(term => term.Trim(' ', '(', ')')).ToArray())
    ];

    /// <summary>The way in for a run that ended, the one that reads that run.</summary>
    private static string[] ReadReleaseWay() =>
        ReadWaysIn().FirstOrDefault(way => way.Any(term => term.StartsWith("github.event.", StringComparison.Ordinal)))
        ?? [];

    /// <summary>It starts when the release, by the name the release has, is over, and from the button.</summary>
    [Test]
    public void TheWorkflow_StartsAfterARelease_AndFromTheButton()
    {
        const string nameKey = "name: ";
        string release = ReadLines(ReleasePath)
            .First(line => line.StartsWith(nameKey, StringComparison.Ordinal))[nameKey.Length..];

        Assert.That(ReadBlock(WorkflowPath, "on:"), Is.EqualTo(new[]
        {
            "workflow_run:",
            $"workflows: [ {release} ]",
            "types: [ completed ]",
            "workflow_dispatch:"
        }));
    }

    /// <summary>The button works from main only, and there is no third way in beside it and a release's.</summary>
    [Test]
    public void TheJob_HasTwoWaysIn_AndTheButtonsIsMainOnly()
    {
        var ways = ReadWaysIn();

        Assert.That(ways, Has.Length.EqualTo(2));
        Assert.That(ways[0], Is.EqualTo(new[]
        {
            "github.event_name == 'workflow_dispatch'",
            "github.ref == 'refs/heads/main'"
        }));
        Assert.That(ReadReleaseWay(), Has.Length.EqualTo(5));
    }

    /// <summary>Another workflow can carry the release's name, so what ended is checked for all it was.</summary>
    [TestCase("github.event.workflow_run.conclusion == 'success'")]
    [TestCase("github.event.workflow_run.event == 'push'")]
    [TestCase("github.event.workflow_run.head_branch == 'main'")]
    [TestCase("github.event.workflow_run.head_repository.full_name == github.repository")]
    [TestCase("github.event.workflow_run.path == '.github/workflows/deploy-sites.yml'")]
    public void AnEndedRun_StartsIt_OnlyWhen(string term) => Assert.That(ReadReleaseWay(), Does.Contain(term));

    /// <summary>What the ended run says about itself is read in the job's condition and nowhere else.</summary>
    [Test]
    public void NothingOfTheRunThatEnded_ReachesARunOrAWith()
    {
        var naming = ReadLines(WorkflowPath)
            .Select(line => line.Trim())
            .Where(line => line.Contains("github.event", StringComparison.Ordinal))
            .ToList();

        Assert.That(naming, Is.Not.Empty.And.SubsetOf(ReadBlock(WorkflowPath, "    if: >-")));
    }

    /// <summary>A run started again uses today's script, not the one of the commit that was released.</summary>
    [Test]
    public void TheCheckout_IsMain()
    {
        Assert.That(FindStep(WorkflowPath, "uses: actions/checkout@"), Does.Contain("ref: main"));
        Assert.That(ReadLines(WorkflowPath).Count(line => line.Contains("actions/checkout@")), Is.EqualTo(1));
    }

    /// <summary>
    /// GitHub's <c>==</c> ignores case, so the variable is read once, by bash's <c>case</c>, which doesn't.
    /// </summary>
    [Test]
    public void TheVariable_IsReadLetterForLetter()
    {
        var first = ReadSteps(WorkflowPath).FirstOrDefault() ?? [];
        var script = first.SkipWhile(line => line != "run: |").Skip(1).ToArray();

        Assert.That(first, Does.Contain("id: asked").And.Contain("IMAGES_CLEAN_UP: ${{ vars.IMAGES_CLEAN_UP }}"));
        Assert.That(ReadLines(WorkflowPath).Count(line => line.Contains("vars.IMAGES_CLEAN_UP")), Is.EqualTo(1));
        Assert.That(script, Has.Length.EqualTo(4));
        Assert.Multiple(() =>
        {
            Assert.That(script[0], Is.EqualTo("case \"$IMAGES_CLEAN_UP\" in"));
            Assert.That(script[1], Is.EqualTo("list|delete) echo \"asked=$IMAGES_CLEAN_UP\" >> \"$GITHUB_OUTPUT\" ;;"));
            Assert.That(script[2], Does.StartWith("*) echo ").And.Not.Contain("GITHUB_OUTPUT"));
            Assert.That(script[3], Is.EqualTo("esac"));
        });
    }

    /// <summary>With the variable off, from the button too, nothing signs in and nothing asks Azure.</summary>
    [Test]
    public void WhileTheVariableAsksForNothing_NoOtherStepRuns()
    {
        var conditions = ReadSteps(WorkflowPath)
            .Skip(1)
            .Select(step => step.FirstOrDefault(line => line.StartsWith("if: ", StringComparison.Ordinal)) ?? "none");

        Assert.That(conditions, Is.EqualTo(new[] { WhenAsked, WhenAsked, WhenAsked, WhenAsked, WhenSignedIn }));
    }

    /// <summary><c>-Delete</c> goes only with exactly <c>delete</c>, since PowerShell's <c>-eq</c> ignores case.</summary>
    [TestCase("louis-agent-app")]
    [TestCase("louis-agent-framework-app")]
    public void ASitesImages_AreDeletedOnlyOnExactlyDelete(string app)
    {
        var step = FindSite(app);
        string call = $"./src/site/deploy/azure/deploy.ps1 images -App {app} -Delete:($env:ASKED -ceq 'delete') ";

        Assert.That(step, Does.Contain("ASKED: ${{ steps.asked.outputs.asked }}"));
        Assert.That(step, Has.One.StartsWith(call));
        Assert.That(ReadLines(WorkflowPath).Count(line => line.Contains("-Delete")), Is.EqualTo(2));
    }

    /// <summary>Both sites are cleaned, louis-agent.dev first, by the script the release runs.</summary>
    [Test]
    public void BothSites_AreCleanedUp_InTwoSteps()
    {
        var calls = ReadLines(WorkflowPath).Where(line => line.Contains("deploy.ps1")).ToList();

        Assert.That(calls, Has.Count.EqualTo(2));
        Assert.That(calls[0], Does.Contain("images -App louis-agent-app "));
        Assert.That(calls[1], Does.Contain("images -App louis-agent-framework-app "));
        Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/deploy.ps1")), Is.True);
    }

    /// <summary>A failure with the first site leaves the second to run, and a failed sign-in runs neither.</summary>
    [Test]
    public void AFailedSite_LeavesTheOtherToRun_AndAFailedSignInRunsNeither()
    {
        Assert.That(FindStep(WorkflowPath, "uses: azure/login@"), Does.Contain("id: sign-in"));
        Assert.That(FindSite("louis-agent-app"), Does.Contain(WhenAsked));
        Assert.That(FindSite("louis-agent-framework-app"), Does.Contain(WhenSignedIn));
    }

    /// <summary>No step's failure is forgiven, so the run is red when either site's clean-up failed.</summary>
    [Test]
    public void AFailedSite_KeepsTheRunRed()
    {
        Assert.That(ReadSteps(WorkflowPath), Is.Not.Empty);
        Assert.That(ReadLines(WorkflowPath), Has.None.Contains("continue-on-error"));
    }

    /// <summary>The run's page is public: its summary gets the script's own lines, never what az answers.</summary>
    [TestCase("louis-agent-app")]
    [TestCase("louis-agent-framework-app")]
    public void TheSummary_GetsOnlyWhatTheScriptPrints(string app)
    {
        var step = FindSite(app);

        Assert.That(step.Where(line => line.Contains("GITHUB_STEP_SUMMARY")), Is.EqualTo(new[]
        {
            $"\"### {app} ($env:ASKED)\", \"\" >> $env:GITHUB_STEP_SUMMARY",
            "if ($_ -is [System.Management.Automation.InformationRecord]) { \"    $_\" >> $env:GITHUB_STEP_SUMMARY }"
        }));
        Assert.That(step, Has.One.EndsWith(" 6>&1 |"));
        Assert.That(ReadLines(WorkflowPath).Count(line => line.Contains("GITHUB_STEP_SUMMARY")), Is.EqualTo(5));
        Assert.That(ReadLines(WorkflowPath), Has.None.Contains("2>&1").And.None.Contains("*>&1"));
    }

    /// <summary>The same check of the Azure ids and the same sign-in as the release's, with no password.</summary>
    [TestCase("name: Check the Azure ids are set")]
    [TestCase("uses: azure/login@")]
    public void TheSignIn_IsTheReleases(string mark)
    {
        var ours = FindStep(WorkflowPath, mark).Where(line => !line.StartsWith("if: ") && !line.StartsWith("id: "));

        Assert.That(ours, Is.Not.Empty.And.EqualTo(FindStep(ReleasePath, mark)));
    }

    /// <summary>The run may do what a release may, and no more.</summary>
    [Test]
    public void ItsRights_AreNoWiderThanTheReleases()
    {
        Assert.That(ReadBlock(WorkflowPath, "permissions:"),
            Is.Not.Empty.And.EqualTo(ReadBlock(ReleasePath, "permissions:")));
        Assert.That(ReadLines(WorkflowPath).Count(line => line.Contains("permissions:")), Is.EqualTo(1));
    }

    /// <summary>A queue of its own, so it can never cancel a release or keep one waiting.</summary>
    [Test]
    public void ItsQueue_IsItsOwn_AndNeverCancels()
    {
        var queue = ReadBlock(WorkflowPath, "concurrency:");

        Assert.That(queue, Is.EqualTo(new[] { "group: clean-up-images", "cancel-in-progress: false" }));
        Assert.That(ReadBlock(ReleasePath, "concurrency:"), Has.None.EqualTo(queue[0]));
    }

    /// <summary>A run that hangs is stopped, or every later one would wait behind it.</summary>
    [Test]
    public void AHungRun_IsStopped() =>
        Assert.That(ReadLines(WorkflowPath), Does.Contain("    timeout-minutes: 30"));
}
