namespace LouisAgent.Core.Tests.Projects;

/// <summary>
/// The workflow that proves a project outside builds an agent from the published packages, restoring them from GitHub
/// Packages with nothing but the run's own token, as a product in its own repository does.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: regex is the last option</seealso>
public class ConsumeWorkflowTests
{
    /// <summary>The workflow's file.</summary>
    private static readonly string WorkflowPath =
        Path.Combine(TestPaths.RepoRoot, ".github/workflows/consume-packages.yml");

    /// <summary>
    /// The shape a version must have before the run writes it into a project: 0.3.0, or 0.3.0-preview.1.
    /// </summary>
    private const string VersionShape = @"^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$";

    /// <summary>Its lines as written; none when the file isn't there, so each test fails on what it holds.</summary>
    private static string[] RawLines() => File.Exists(WorkflowPath) ? File.ReadAllLines(WorkflowPath) : [];

    /// <summary>Its lines, trimmed.</summary>
    private static List<string> Lines() => [.. RawLines().Select(line => line.Trim())];

    /// <summary>
    /// The lines of its shell scripts: each <c>run:</c> line, and the lines under it that are indented deeper.
    /// </summary>
    private static List<string> RunLines()
    {
        var run = new List<string>();
        int? runIndent = null;
        foreach (string line in RawLines())
        {
            // A blank line, or one deeper than the run key, is still inside its script.
            int indent = line.Length - line.TrimStart().Length;
            if (runIndent is { } key && (line.Trim().Length == 0 || indent > key))
            {
                run.Add(line);
                continue;
            }

            // A step may open with its run key, as "- run: …", so the key's column is after the dash.
            string entry = line.TrimStart().TrimStart('-').TrimStart();
            runIndent = entry.StartsWith("run:") ? line.Length - entry.Length : null;
            if (runIndent is not null) run.Add(line);
        }

        return run;
    }

    /// <summary>
    /// It runs by hand, and as the publish workflow's last job, with both versions given each way. A pull request
    /// doesn't start it: the integration tests build its program against the code on each one.
    /// </summary>
    [Test]
    public void ItRunsByHand_AndAfterEveryRelease()
    {
        var lines = Lines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("workflow_dispatch:").And.Contain("workflow_call:"));
            Assert.That(lines, Has.None.StartsWith("pull_request:"));
            Assert.That(lines.Count(line => line == "version:"), Is.EqualTo(2), "the engine's version, each way");
            Assert.That(lines.Count(line => line == "testing-version:"), Is.EqualTo(2), "the helpers', each way");
            Assert.That(lines.Count(line => line == "type: string"), Is.EqualTo(2), "a call passes them as text");
        });
    }

    /// <summary>It may read packages and nothing more, and its only key is the run's own token.</summary>
    [Test]
    public void ItReadsPackages_WithTheRunsTokenAlone()
    {
        var lines = Lines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("packages: read"));
            Assert.That(lines, Has.None.Contains("packages: write"));
            Assert.That(lines, Has.Some.Contains("secrets.GITHUB_TOKEN"));
            Assert.That(lines.Where(line => line.Contains("secrets.")),
                Is.All.Contains("secrets.GITHUB_TOKEN"), "no other secret");
        });
    }

    /// <summary>
    /// It knows only the feed: a project outside the repository restores the engine and the test helpers from GitHub
    /// Packages and runs an agent, and the run checks the agent's answer.
    /// </summary>
    [Test]
    public void AProjectOutside_RestoresFromTheFeed_AndRunsAnAgent()
    {
        var lines = Lines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Some.Contains("https://nuget.pkg.github.com/bosbevk/index.json"));
            Assert.That(lines, Has.Some.Contains("Include=\"LouisAgent.Core\"")
                .And.Some.Contains("Include=\"LouisAgent.Testing\""));
            Assert.That(lines, Has.Some.Contains("AgentEngine.CreateBuilder("));
            Assert.That(lines, Has.Some.Contains("grep -q \"hello from the packages\""));
        });
    }

    /// <summary>
    /// The test helpers are released on their own, so the run restores them at the version of their own it is given.
    /// </summary>
    [Test]
    public void TheTestHelpers_AreRestoredAtTheirOwnVersion()
    {
        var lines = Lines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("testing-version:"));
            Assert.That(lines, Does.Contain("TESTING_VERSION: ${{ inputs.testing-version }}"));
            Assert.That(lines, Does.Contain(
                "<PackageReference Include=\"LouisAgent.Testing\" Version=\"$TESTING_VERSION\" />"));
        });
    }

    /// <summary>
    /// What a person types reaches a script only through the environment, never pasted into its text, where a quote
    /// in it would run as a command.
    /// </summary>
    [Test]
    public void NoScript_HoldsAnInputInItsText()
    {
        var run = RunLines();

        Assert.Multiple(() =>
        {
            Assert.That(run, Is.Not.Empty, "the workflow has its scripts");
            Assert.That(run, Has.None.Contains("${{ inputs."));
        });
    }

    /// <summary>
    /// Each version is checked against a version's exact shape before the project that names it is written, so a
    /// value with anything else in it stops the run.
    /// </summary>
    [Test]
    public void EachVersion_IsCheckedBeforeTheProjectIsWritten()
    {
        var lines = Lines();
        int project = lines.IndexOf("cat > Consumer.csproj <<EOF");
        int engine = lines.FindIndex(line => line.StartsWith($"[[ \"$VERSION\" =~ {VersionShape} ]] ||"));
        int helpers = lines.FindIndex(line => line.StartsWith($"[[ \"$TESTING_VERSION\" =~ {VersionShape} ]] ||"));

        Assert.Multiple(() =>
        {
            Assert.That(project, Is.Positive, "the run writes the project");
            Assert.That(engine, Is.Positive.And.LessThan(project), "the engine's version is checked first");
            Assert.That(helpers, Is.Positive.And.LessThan(project), "the test helpers' version is checked first");
        });
    }
}
