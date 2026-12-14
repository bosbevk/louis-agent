namespace LouisAgent.Core.Tests.Projects;

/// <summary>
/// F166.2: the workflow that publishes the framework's packages. A version tag starts it and nothing else does; it
/// sees the history MinVer needs, packs the projects the commit's tags name and never the whole solution, and pushes
/// to GitHub Packages with the run's own token (Louis's picks C, A and the updated A).
/// </summary>
/// <remarks>
/// Plain string checks on the file's lines, as <c>DeployWorkflowTests</c> holds the deploy (ADR 0057).
/// </remarks>
public class PublishWorkflowTests
{
    /// <summary>The workflow's file.</summary>
    private static readonly string WorkflowPath =
        Path.Combine(TestPaths.RepoRoot, ".github/workflows/publish-packages.yml");

    /// <summary>Its lines, trimmed; none when the file isn't there, so each test fails on what it holds.</summary>
    private static List<string> Lines() =>
        File.Exists(WorkflowPath) ? [.. File.ReadAllLines(WorkflowPath).Select(line => line.Trim())] : [];

    /// <summary>A package's tag starts it, and no branch, pull request or button does.</summary>
    [Test]
    public void OnlyAPackagesTag_StartsIt()
    {
        var lines = Lines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("tags: [ 'LouisAgent.*-*' ]"));
            Assert.That(lines, Has.None.StartsWith("branches:").And.None.StartsWith("pull_request:")
                .And.None.StartsWith("workflow_dispatch:"));
        });
    }

    /// <summary>It may write packages and only read the code, and it sees every tag, as MinVer needs.</summary>
    [Test]
    public void ItWritesPackages_AndSeesTheTags()
    {
        var lines = Lines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("packages: write"));
            Assert.That(lines, Does.Contain("contents: read"));
            Assert.That(lines, Does.Contain("fetch-depth: 0"));
        });
    }

    /// <summary>
    /// It packs the projects the commit's tags name, one by one, never the solution, and pushes them to this account's
    /// feed with the run's own token; a package already there is skipped, so the run for a second tag on the same
    /// commit has nothing left to do.
    /// </summary>
    [Test]
    public void ItPacksTheTaggedProjects_AndPushesWithTheRunsToken()
    {
        var lines = Lines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Some.Contains("git tag --points-at HEAD"));
            Assert.That(lines, Has.Some.StartsWith("dotnet pack \"$project\""));
            Assert.That(lines, Has.None.Contains("dotnet pack louis-agent-solution.sln"));
            Assert.That(lines, Has.Some.Contains("https://nuget.pkg.github.com/bosbevk/index.json")
                .And.Some.Contains("secrets.GITHUB_TOKEN").And.Some.Contains("--skip-duplicate"));
        });
    }

    /// <summary>
    /// Every host's audit coverage runs before the first package is packed, so a host that names the wrong caller in
    /// its audit record stops the release; a failing test fails the step, and a failed step ends the job.
    /// </summary>
    [Test]
    public void TheAuditCoverage_RunsBeforeTheFirstPack()
    {
        var lines = Lines();
        int coverage = lines.FindIndex(line => line.StartsWith("dotnet test") && line.Contains("Category=AuditCoverage"));
        int pack = lines.FindIndex(line => line.StartsWith("dotnet pack"));

        Assert.Multiple(() =>
        {
            Assert.That(coverage, Is.GreaterThanOrEqualTo(0), "the workflow runs the audit coverage");
            Assert.That(pack, Is.GreaterThan(coverage), "and runs it before the first pack");
            Assert.That(lines, Has.None.Contains("continue-on-error"), "a failure is not let through");
        });
    }

    /// <summary>
    /// The coverage step names the category the hosts' fixtures carry, so a rename of either side fails here, and it
    /// stops the release when that name matches no test at all, since a filter that matches nothing passes.
    /// </summary>
    [Test]
    public void TheAuditCoverage_NamesTheFixturesCategory_AndFailsWhenNoTestRan()
    {
        var lines = Lines();
        string? command = lines.Find(line => line.StartsWith("dotnet test") && line.Contains("Category="));
        string category = command?.Split("Category=")[1].Split('"')[0] ?? "";
        int error = lines.FindIndex(line => line.Contains("::error::No audit-coverage test ran; the filter matches nothing."));

        Assert.Multiple(() =>
        {
            Assert.That(category, Is.EqualTo(HostAuditContract.CoverageCategory));
            Assert.That(command, Does.Contain("--logger trx"), "the run leaves the results to count");
            Assert.That(lines, Has.Some.Contains("executed="), "the executed counters are summed");
            Assert.That(error, Is.GreaterThanOrEqualTo(0), "a count of zero is named");
            Assert.That(lines.Skip(error + 1).FirstOrDefault(), Is.EqualTo("exit 1"), "and fails the step");
        });
    }

    /// <summary>
    /// The token writes packages in the publish job alone; the audit coverage runs in a job before it, which the
    /// publish job waits for, so the tests never run with the right to write.
    /// </summary>
    [Test]
    public void OnlyThePublishJob_MayWritePackages_AfterTheCoverageJob()
    {
        var all = Lines();
        var publish = JobLines("publish");
        var coverageJob = JobLines("audit-coverage");

        Assert.Multiple(() =>
        {
            Assert.That(all.Count(line => line == "packages: write"), Is.EqualTo(1));
            Assert.That(publish, Does.Contain("packages: write"));
            Assert.That(coverageJob, Has.Some.StartsWith("dotnet test").And.Some.Contains("Category="));
            Assert.That(coverageJob, Has.None.Contains("packages:").And.None.Contains("continue-on-error"));
            Assert.That(publish, Does.Contain("needs: audit-coverage"));
            Assert.That(publish, Has.None.StartsWith("dotnet test"));
        });
    }

    /// <summary>Every checkout drops the token from the repository's config; no later step pushes or fetches by it.</summary>
    [Test]
    public void EveryCheckout_KeepsNoCredentials()
    {
        var lines = Lines();
        var checkouts = lines.Select((line, index) => (line, index)).Where(item => item.line.Contains("actions/checkout")).ToList();

        Assert.That(checkouts, Has.Count.EqualTo(2));
        foreach (var (_, index) in checkouts)
        {
            var step = lines.Skip(index + 1).TakeWhile(line => !line.StartsWith("- ")).ToList();
            Assert.That(step, Does.Contain("persist-credentials: false"));
        }
    }

    /// <summary>A job's trimmed lines: the ones under its two-space key, up to the next job's.</summary>
    private static List<string> JobLines(string job)
    {
        var raw = File.Exists(WorkflowPath) ? File.ReadAllLines(WorkflowPath) : [];
        return [.. raw.SkipWhile(line => line != $"  {job}:")
            .Skip(1).TakeWhile(line => !(line.StartsWith("  ") && !line.StartsWith("   ") && line.Trim() != ""))
            .Select(line => line.Trim())];
    }

    /// <summary>
    /// Before anything is pushed, every framework package a packed one depends on is in the same batch or already on
    /// the feed at the version it names; one that is neither stops the run (Louis's updated pick A, the guard).
    /// </summary>
    [Test]
    public void TheGuard_ChecksEachFrameworkDependency_BeforeThePush()
    {
        var lines = Lines();
        int guard = lines.FindIndex(line => line == "- name: Check every framework package they need is published");
        int push = lines.FindIndex(line => line == "- name: Push them to GitHub Packages");

        Assert.Multiple(() =>
        {
            Assert.That(guard, Is.GreaterThanOrEqualTo(0).And.LessThan(push), "the guard runs before the push");
            Assert.That(lines, Has.Some.Contains("unzip -p").And.Some.Contains("<dependency id=\"LouisAgent\\."));
            Assert.That(lines, Has.Some.Contains("out/$name.$version.nupkg"), "a package of the same batch counts");
            Assert.That(lines, Has.Some.Contains("users/bosbevk/packages/nuget/$name/versions"), "so does the feed");
            Assert.That(lines, Has.Some.Contains("exit 1"));
        });
    }
}
