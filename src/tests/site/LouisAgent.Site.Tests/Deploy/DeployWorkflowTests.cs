namespace LouisAgent.Site.Tests.Deploy;

/// <summary>
/// Holds the GitHub workflow that deploys the framework's two sites: it signs in to Azure with no stored password,
/// runs only <c>deploy.ps1 release</c>, and starts by itself on a merge that can have changed a site, one at a time.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
public class DeployWorkflowTests
{
    /// <summary>The line that opens the push trigger, at the depth it stands in the workflow.</summary>
    private const string PushKey = "  push:";

    /// <summary>How far in the push trigger's own lines stand.</summary>
    private const string PushSettingIndent = "    ";

    /// <summary>The key under the push trigger that lists the paths no release starts for.</summary>
    private const string IgnoreKey = "paths-ignore:";

    /// <summary>How a skipped path ends when it takes a whole folder.</summary>
    private const string WholeFolder = "/**";

    private static readonly string WorkflowPath =
        Path.Combine(TestPaths.RepoRoot, ".github/workflows/deploy-sites.yml");

    /// <summary>The workflow's lines, none when the file is gone.</summary>
    private static string[] ReadLines() => File.Exists(WorkflowPath) ? File.ReadAllLines(WorkflowPath) : [];

    /// <summary>The workflow's lines without their indent.</summary>
    private static IEnumerable<string> ReadTrimmedLines() => ReadLines().Select(line => line.Trim());

    /// <summary>The paths a push may change without starting a release, as its trigger lists them.</summary>
    private static string[] ReadIgnoredPaths() =>
    [
        .. ReadLines()
            .SkipWhile(line => line != PushKey)
            .Skip(1)
            .TakeWhile(line => line.StartsWith(PushSettingIndent, StringComparison.Ordinal))
            .Select(line => line.Trim())
            .Where(line => line.StartsWith(IgnoreKey, StringComparison.Ordinal))
            .SelectMany(line => line[IgnoreKey.Length..]
                .Split(['[', ']', ',', ' ', '\''], StringSplitOptions.RemoveEmptyEntries))
    ];

    /// <summary>A short-lived token GitHub signs per run, and nothing that looks like a stored password.</summary>
    [Test]
    public void TheWorkflow_SignsInWithoutAPassword()
    {
        Assert.That(ReadTrimmedLines(), Does.Contain("id-token: write"), "the OIDC token needs id-token: write");
        Assert.That(ReadTrimmedLines(), Has.Some.Contains("uses: azure/login@"));
        Assert.That(ReadTrimmedLines(), Has.None.Contains("client-secret").And.None.StartsWith("creds:"));
    }

    /// <summary>The one verb the deploy identity is for; secrets and domain are a person's, from their own PC.</summary>
    [Test]
    public void TheWorkflow_RunsReleaseOnly()
    {
        var calls = ReadTrimmedLines().Where(line => line.Contains("deploy.ps1", StringComparison.Ordinal)).ToList();

        Assert.That(calls, Is.Not.Empty);
        Assert.That(calls, Is.All.Contains("deploy.ps1 release"));
    }

    /// <summary>
    /// Each release runs the script where it stands, beside the sites' yaml: a path left behind would fail only on
    /// the next merge.
    /// </summary>
    [Test]
    public void TheWorkflow_RunsTheScriptBesideTheSites()
    {
        var calls = ReadTrimmedLines().Where(line => line.StartsWith("run:", StringComparison.Ordinal) &&
                                            line.Contains("deploy.ps1", StringComparison.Ordinal)).ToList();

        Assert.That(calls, Is.Not.Empty);
        Assert.That(calls, Is.All.StartWith("run: ./src/site/deploy/azure/deploy.ps1 "));
        Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/deploy.ps1")), Is.True);
    }

    /// <summary>
    /// A release goes to louis-agent.dev, then to framework.louis-agent.dev, and the summary lists each app's
    /// revisions from the apps' own group. Puls is not released from here.
    /// </summary>
    [Test]
    public void TheWorkflow_ReleasesBothSites()
    {
        var calls = ReadTrimmedLines()
            .Where(line => line.StartsWith("run:", StringComparison.Ordinal) &&
                           line.Contains("deploy.ps1 release", StringComparison.Ordinal))
            .ToList();

        Assert.That(calls, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(calls[0], Does.EndWith("-App louis-agent-app"));
            Assert.That(calls[1], Does.EndWith("-App louis-agent-framework-app"));
            Assert.That(ReadTrimmedLines(), Has.Some.Contains("-n louis-agent-app -g rg-louis-agent-za"));
            Assert.That(ReadTrimmedLines(), Has.Some.Contains("-n louis-agent-framework-app -g rg-louis-agent-za"));
            Assert.That(ReadTrimmedLines(), Has.None.Contains("puls-app"));
        });
    }

    /// <summary>
    /// A release starts from a push to main or the button, never from a pull request, and waits on no CI run: every
    /// pull request is tested with main merged in before it can merge.
    /// </summary>
    [Test]
    public void TheWorkflow_DeploysOnTheMerge()
    {
        var lines = ReadTrimmedLines();

        Assert.That(lines, Does.Contain("push:").And.Contain("workflow_dispatch:"));
        Assert.That(lines, Does.Contain("branches: [ main ]"));
        Assert.That(lines, Has.None.StartsWith("workflow_run:").And.None.StartsWith("pull_request:"));
        Assert.That(lines, Has.None.Contains("workflow_run"), "nothing reads a CI run any more");
    }

    /// <summary>
    /// Only a push that changed nothing but Claude's instructions is skipped. A change to the docs still releases,
    /// since the guide answers from the docs in the image.
    /// </summary>
    [Test]
    public void APush_SkipsTheRelease_OnlyForClaudesFolder() =>
        Assert.That(ReadIgnoredPaths(), Is.EqualTo(new[] { ".claude/**" }));

    /// <summary>A release may skip only what no image holds, or a merge would leave a site behind.</summary>
    [Test]
    public void EverySkippedPath_IsKeptOutOfTheImages()
    {
        var skipped = ReadIgnoredPaths();
        string[] keptOut = File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, ".dockerignore"));

        // The ignore file names a folder bare, where the workflow's pattern takes everything under it.
        Assert.That(skipped, Is.Not.Empty.And.All.EndsWith(WholeFolder));
        Assert.That(skipped.Select(path => path[..^WholeFolder.Length]), Is.SubsetOf(keptOut));
    }

    /// <summary>A second deploy waits for the first, which is never stopped half-way.</summary>
    [Test]
    public void Deploys_QueueAndNeverCancel() =>
        Assert.That(ReadTrimmedLines(), Does.Contain("cancel-in-progress: false"));
}
