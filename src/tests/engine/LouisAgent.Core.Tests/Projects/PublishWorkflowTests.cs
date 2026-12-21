using YamlDotNet.RepresentationModel;

namespace LouisAgent.Core.Tests.Projects;

/// <summary>
/// The workflow that publishes the framework's packages, started by a merge to main or a version tag. A first job that
/// only reads says what it releases; the publish packs those projects, never the whole solution, and pushes them to
/// GitHub Packages with the run's own token, and a job of its own then tags the commit.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: regex is the last option</seealso>
public class PublishWorkflowTests
{
    /// <summary>The workflow's file.</summary>
    private static readonly string WorkflowPath =
        Path.Combine(TestPaths.RepoRoot, ".github/workflows/publish-packages.yml");

    /// <summary>Its lines as written; none when the file isn't there, so each test fails on what it holds.</summary>
    private static string[] ReadRawLines() => File.Exists(WorkflowPath) ? File.ReadAllLines(WorkflowPath) : [];

    /// <summary>Its lines, trimmed.</summary>
    private static List<string> ReadLines() => [.. ReadRawLines().Select(line => line.Trim())];

    /// <summary>The permissions of a job that may only read the code.</summary>
    private static readonly Dictionary<string, string> ReadOnly = new() { ["contents"] = "read" };

    /// <summary>
    /// A first job, which may only read, runs the finder over the whole history, for the tags on a tag's push and for
    /// what changed on a merge, and hands on its one line of releases. The audit coverage and the publish wait for it,
    /// and run only when that line names something.
    /// </summary>
    [Test]
    public void TheFindJob_RunsFirst_AndOnlyReads()
    {
        var find = Job("find");
        var checkout = Steps(find).FirstOrDefault(IsCheckout);
        var finder = Steps(find).FirstOrDefault(step => Text(step, "id") == "releases");
        string run = Text(finder, "run") ?? "";

        Assert.Multiple(() =>
        {
            Assert.That(Texts(Child(find, "needs")), Is.Empty, "it waits for no job");
            Assert.That(Pairs(Child(find, "permissions")), Is.EqualTo(ReadOnly), "it may only read the code");
            Assert.That(Text(checkout, "with", "fetch-depth"), Is.EqualTo("0"), "it sees the whole history");
            Assert.That(Text(checkout, "with", "persist-credentials"), Is.EqualTo("false"));
            Assert.That(Text(finder, "env", "REF_TYPE"), Is.EqualTo("${{ github.ref_type }}"),
                "GitHub says which push");
            Assert.That(run, Does.Contain("tag) releases=$(bash .github/scripts/find-releases.sh --tags) ;;"),
                "a tag's push releases the tags on its commit");
            Assert.That(run, Does.Contain("branch) releases=$(bash .github/scripts/find-releases.sh) ;;"),
                "a merge releases what it changed");
            Assert.That(run, Does.Contain("echo \"releases=$releases\" >> \"$GITHUB_OUTPUT\""), "as one line");
            Assert.That(Text(find, "outputs", "releases"), Is.EqualTo("${{ steps.releases.outputs.releases }}"));
            foreach (string job in new[] { "audit-coverage", "publish" })
            {
                Assert.That(Texts(Child(Job(job), "needs")), Does.Contain("find"), $"{job} waits for it");
                Assert.That(Text(Job(job), "if"), Is.EqualTo("needs.find.outputs.releases != ''"),
                    $"{job} runs only when there is something to release");
            }
        });
    }

    /// <summary>
    /// The workflow as YAML; an empty map when the file isn't there, so each test fails on what it holds.
    /// </summary>
    private static YamlMappingNode ReadWorkflow()
    {
        if (!File.Exists(WorkflowPath)) return new YamlMappingNode();
        var stream = new YamlStream();
        using var reader = new StringReader(File.ReadAllText(WorkflowPath));
        stream.Load(reader);
        return stream.Documents[0].RootNode as YamlMappingNode ?? new YamlMappingNode();
    }

    /// <summary>A job of the workflow, or none.</summary>
    private static YamlNode? Job(string name) => Child(ReadWorkflow(), "jobs", name);

    /// <summary>The node down this path of keys, or none where a key is missing.</summary>
    private static YamlNode? Child(YamlNode? node, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (node is not YamlMappingNode map || !map.Children.TryGetValue(new YamlScalarNode(key), out node))
                return null;
        }

        return node;
    }

    /// <summary>The text down this path of keys, or none.</summary>
    private static string? Text(YamlNode? node, params string[] keys) => (Child(node, keys) as YamlScalarNode)?.Value;

    /// <summary>The texts of a list, or the one text a key holds alone, as <c>needs: find</c> does.</summary>
    private static List<string> Texts(YamlNode? node) => node switch
    {
        YamlSequenceNode list => [.. list.Children.Select(item => Text(item) ?? "")],
        YamlScalarNode one => [one.Value ?? ""],
        _ => []
    };

    /// <summary>A map's keys and their texts, as a job's permissions are.</summary>
    private static Dictionary<string, string> Pairs(YamlNode? node) => node is YamlMappingNode map
        ? map.Children.ToDictionary(pair => Text(pair.Key) ?? "", pair => Text(pair.Value) ?? "")
        : [];

    /// <summary>A job's steps; a job that calls another workflow has none.</summary>
    private static IEnumerable<YamlMappingNode> Steps(YamlNode? job) =>
        (Child(job, "steps") as YamlSequenceNode)?.Children.OfType<YamlMappingNode>() ?? [];

    /// <summary>Every step of every job.</summary>
    private static IEnumerable<YamlMappingNode> AllSteps() =>
        (Child(ReadWorkflow(), "jobs") as YamlMappingNode)?.Children.Values.SelectMany(Steps) ?? [];

    /// <summary>A step that checks the repository out.</summary>
    private static bool IsCheckout(YamlNode step) =>
        Text(step, "uses")?.StartsWith("actions/checkout", StringComparison.Ordinal) == true;

    /// <summary>
    /// Every merge to main starts it, whatever files it changed, and so does a package's tag; no other branch, pull
    /// request or button does.
    /// </summary>
    [Test]
    public void AMergeToMain_OrAPackagesTag_StartsIt()
    {
        var on = Child(ReadWorkflow(), "on");
        var push = Child(on, "push");

        Assert.Multiple(() =>
        {
            Assert.That(Pairs(on).Keys, Is.EqualTo(new[] { "push" }), "a push, and nothing else");
            Assert.That(Pairs(push).Keys, Is.EquivalentTo(new[] { "branches", "tags" }), "with no filter on paths");
            Assert.That(Texts(Child(push, "branches")), Is.EqualTo(new[] { "main" }));
            Assert.That(Texts(Child(push, "tags")), Is.EqualTo(new[] { "LouisAgent.*-*" }));
        });
    }

    /// <summary>One release runs at a time, and the ones behind it wait their turn instead of being dropped.</summary>
    [Test]
    public void OnePublishAtATime_TheRestQueued()
    {
        var oneAtATime = new Dictionary<string, string>
        {
            ["group"] = "publish-packages",
            ["cancel-in-progress"] = "false",
            ["queue"] = "max"
        };

        Assert.That(Pairs(Child(ReadWorkflow(), "concurrency")), Is.EqualTo(oneAtATime));
    }

    /// <summary>What a step reads the finder's line of releases by.</summary>
    private const string FoundReleases = "${{ needs.find.outputs.releases }}";

    /// <summary>
    /// A step gets the releases as a variable of its environment, so a name can never run as a command; no script has
    /// a value written into it.
    /// </summary>
    [Test]
    public void TheReleases_ReachAStepOnlyThroughItsEnvironment()
    {
        int written = ReadLines().Count(line => line.Contains(FoundReleases));
        int throughTheEnvironment = AllSteps()
            .Sum(step => Pairs(Child(step, "env")).Values.Count(value => value == FoundReleases));

        Assert.Multiple(() =>
        {
            Assert.That(throughTheEnvironment, Is.Positive, "a step reads them");
            Assert.That(written, Is.EqualTo(throughTheEnvironment), "and nothing takes them any other way");
            Assert.That(AllSteps().Select(step => Text(step, "run") ?? ""), Has.None.Contains("${{"));
        });
    }

    /// <summary>
    /// The publish leaves its own checkout with a tag for each release and no other before it packs, so a merge's
    /// releases are packed as a person's tags are. A release's tag already on the commit is left as it is.
    /// </summary>
    [Test]
    public void TheReleases_AreTaggedLocally_BeforeThePack()
    {
        var steps = Steps(Job("publish")).ToList();
        int tagging = steps.FindIndex(step => Text(step, "env", "RELEASES") == FoundReleases);
        int pack = steps.FindIndex(step => Text(step, "name") == "Pack the packages tagged on this commit");
        string run = Text(steps.ElementAtOrDefault(tagging), "run") ?? "";

        Assert.Multiple(() =>
        {
            Assert.That(tagging, Is.GreaterThanOrEqualTo(0).And.LessThan(pack), "tagged, and then packed");
            Assert.That(run, Does.Contain("for release in $RELEASES; do"), "each release");
            Assert.That(run, Does.Contain("if [ -z \"$(git tag --points-at HEAD --list \"$release\")\" ]; then"),
                "that isn't on the commit yet");
            Assert.That(run, Does.Contain("git tag \"$release\" HEAD"), "gets a lightweight tag on it");
            Assert.That(AllSteps().Select(step => Text(step, "run") ?? ""), Has.None.Contains("git push"),
                "which stays in the run's own checkout");
        });
    }

    /// <summary>It may write packages and only read the code, and it sees every tag, as MinVer needs.</summary>
    [Test]
    public void ItWritesPackages_AndSeesTheTags()
    {
        var lines = ReadLines();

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
        var lines = ReadLines();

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
        var lines = ReadLines();
        int coverage = lines.FindIndex(line =>
            line.StartsWith("dotnet test") && line.Contains("Category=AuditCoverage"));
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
        var lines = ReadLines();
        string? command = lines.Find(line => line.StartsWith("dotnet test") && line.Contains("Category="));
        string category = command?.Split("Category=")[1].Split('"')[0] ?? "";
        int error = lines.FindIndex(line =>
            line.Contains("::error::No audit-coverage test ran; the filter matches nothing."));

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
        var all = ReadLines();
        var publish = ReadJobLines("publish");
        var coverageJob = ReadJobLines("audit-coverage");

        Assert.Multiple(() =>
        {
            Assert.That(all.Count(line => line == "packages: write"), Is.EqualTo(1));
            Assert.That(publish, Does.Contain("packages: write"));
            Assert.That(coverageJob, Has.Some.StartsWith("dotnet test").And.Some.Contains("Category="));
            Assert.That(coverageJob, Has.None.Contains("packages:").And.None.Contains("continue-on-error"));
            Assert.That(Texts(Child(Job("publish"), "needs")), Does.Contain("audit-coverage"));
            Assert.That(publish, Has.None.StartsWith("dotnet test"));
        });
    }

    /// <summary>
    /// Every checkout drops the token from the repository's config; no later step pushes or fetches by it.
    /// </summary>
    [Test]
    public void EveryCheckout_KeepsNoCredentials()
    {
        var checkouts = AllSteps().Where(IsCheckout).ToList();

        Assert.That(checkouts, Has.Count.EqualTo(4), "the finder's, the audit coverage's, the publish's and the tag's");
        Assert.That(checkouts.Select(step => Text(step, "with", "persist-credentials")), Has.All.EqualTo("false"));
    }

    /// <summary>The permissions of the job that tags, which may write no package.</summary>
    private static readonly Dictionary<string, string> WritesContents = new() { ["contents"] = "write" };

    /// <summary>The tag job's checkout: its script alone, at the commit it tags, with no credentials kept.</summary>
    private static readonly Dictionary<string, string> TheTagScriptAlone = new()
    {
        ["ref"] = "${{ github.sha }}",
        ["fetch-depth"] = "1",
        ["persist-credentials"] = "false",
        ["sparse-checkout"] = ".github/scripts/tag-releases.sh",
        ["sparse-checkout-cone-mode"] = "false"
    };

    /// <summary>What the tag job hands its script: the run's own token, the releases and the commit.</summary>
    private static readonly Dictionary<string, string> TheTagScriptsEnvironment = new()
    {
        ["GH_TOKEN"] = "${{ secrets.GITHUB_TOKEN }}",
        ["RELEASES"] = FoundReleases,
        ["SHA"] = "${{ github.sha }}"
    };

    /// <summary>
    /// The token writes the repository in the tag job alone, which only runs its script, and only once the publish has
    /// passed, so no tag claims a version the feed doesn't have. The check from outside waits for it.
    /// </summary>
    [Test]
    public void OnlyTheTagJob_MayWriteContents()
    {
        var tag = Job("tag");
        var steps = Steps(tag).ToList();
        var lines = ReadJobLines("tag");

        Assert.Multiple(() =>
        {
            Assert.That(ReadLines().Count(line => line.StartsWith("contents: write")), Is.EqualTo(1), "in one job");
            Assert.That(Pairs(Child(tag, "permissions")), Is.EqualTo(WritesContents), "the tag job, and no more");
            Assert.That(Texts(Child(tag, "needs")), Is.EquivalentTo(new[] { "find", "publish" }));
            Assert.That(Child(tag, "if"), Is.Null, "a publish that failed or was skipped tags nothing");
            Assert.That(ReadLines(), Has.None.Contains("always()").And.None.Contains("cancelled()"));
            Assert.That(ReadLines(), Has.None.Contains("failure()").And.None.Contains("continue-on-error"));
            Assert.That(lines, Has.None.Contains("dotnet"), "it runs nothing of the framework's");

            Assert.That(steps, Has.Count.EqualTo(2), "a checkout and the script");
            Assert.That(Pairs(Child(steps.FirstOrDefault(IsCheckout), "with")), Is.EqualTo(TheTagScriptAlone));
            Assert.That(Text(steps.LastOrDefault(), "run"), Is.EqualTo("bash .github/scripts/tag-releases.sh"));
            Assert.That(Pairs(Child(steps.LastOrDefault(), "env")), Is.EqualTo(TheTagScriptsEnvironment));
            Assert.That(Texts(Child(Job("consume"), "needs")), Does.Contain("tag"), "the check comes last");
        });
    }

    /// <summary>
    /// Every run, whatever started it and however often it was run again, stops right before the push when a version is
    /// on the feed from another commit.
    /// </summary>
    [Test]
    public void AVersionOnTheFeedFromAnotherCommit_StopsEveryRun_BeforeThePush()
    {
        var steps = Steps(Job("publish")).ToList();
        int check = steps.FindIndex(step =>
            Text(step, "name") == "Check no version is on the feed from another commit");
        int push = steps.FindIndex(step => Text(step, "name") == "Push them to GitHub Packages");
        var step = steps.ElementAtOrDefault(check);

        Assert.Multiple(() =>
        {
            Assert.That(check, Is.GreaterThanOrEqualTo(0).And.LessThan(push), "checked, and then pushed");
            Assert.That(Child(step, "if"), Is.Null, "a merge or a tag, a first attempt or a later one");
            Assert.That(ReadLines(), Has.None.Contains("run_attempt"));
            Assert.That(Text(step, "env", "RELEASES"), Is.EqualTo(FoundReleases), "what this run releases");
            Assert.That(Text(step, "env", "GH_TOKEN"), Is.EqualTo("${{ secrets.GITHUB_TOKEN }}"));
            Assert.That(Text(step, "run") ?? "", Does.Contain("$GITHUB_SHA").And.Contain("exit 1"),
                "another commit than this one fails the step");
            Assert.That(ReadLines(), Has.None.Contains("--location-trusted"),
                "and the token never follows the download to another host");
        });
    }

    /// <summary>A job's trimmed lines: the ones under its two-space key, up to the next job's.</summary>
    private static List<string> ReadJobLines(string job)
    {
        return
        [
            .. ReadRawLines().SkipWhile(line => line != $"  {job}:")
                .Skip(1).TakeWhile(line => !IsJobKey(line))
                .Select(line => line.Trim())
        ];
    }

    /// <summary>A job's own key line: indented two spaces under <c>jobs:</c>, and no deeper.</summary>
    private static bool IsJobKey(string line) =>
        line.StartsWith("  ") && !line.StartsWith("   ") && line.Trim() != "";

    /// <summary>
    /// Before anything is pushed, every framework package a packed one depends on is in the same batch or already on
    /// the feed at the version it names; one that is neither stops the run.
    /// </summary>
    [Test]
    public void TheGuard_ChecksEachFrameworkDependency_BeforeThePush()
    {
        var lines = ReadLines();
        int guard = lines.FindIndex(line => line == "- name: Check every framework package they need is published");
        int push = lines.FindIndex(line => line == "- name: Push them to GitHub Packages");

        Assert.Multiple(() =>
        {
            Assert.That(guard, Is.GreaterThanOrEqualTo(0).And.LessThan(push), "the guard runs before the push");
            Assert.That(lines, Has.Some.Contains("unzip -p").And.Some.Contains("<dependency id=\"LouisAgent\\."));
            Assert.That(lines, Has.Some.Contains("out/$name.$version.nupkg"), "a package of the same batch counts");
            Assert.That(lines, Has.Some.Contains("users/bosbevk/packages/nuget/$name/versions"), "so does the feed");
            Assert.That(lines.Where(line => line.Contains("packages/nuget/$name/versions")),
                Has.All.Contains("--paginate"), "every page of it");
            Assert.That(lines, Has.Some.Contains("exit 1"));
        });
    }

    /// <summary>
    /// Its last job, once the publish and the tags are done, runs the Consume packages check on the engine and the test
    /// helpers as they now stand: each one's newest tag on this commit, or else its newest before it. The check may
    /// only read.
    /// </summary>
    [Test]
    public void AfterThePublish_TheEngineAndItsHelpers_AreProvedFromOutside()
    {
        var raw = ReadRawLines();
        var publish = ReadJobLines("publish");
        var consume = ReadJobLines("consume");

        Assert.Multiple(() =>
        {
            Assert.That(Array.IndexOf(raw, "  consume:"), Is.GreaterThan(Array.IndexOf(raw, "  publish:")),
                "the check comes after the publish");
            Assert.That(raw.LastOrDefault(IsJobKey), Is.EqualTo("  consume:"), "the check is the last job");
            Assert.That(Texts(Child(Job("consume"), "needs")), Is.EquivalentTo(new[] { "publish", "tag" }));
            Assert.That(consume, Does.Contain("uses: ./.github/workflows/consume-packages.yml"));
            Assert.That(consume, Does.Contain("version: ${{ needs.publish.outputs.core-version }}"));
            Assert.That(consume, Does.Contain("testing-version: ${{ needs.publish.outputs.testing-version }}"));
            Assert.That(consume, Does.Contain("contents: read").And.Contain("packages: read"));
            Assert.That(consume, Has.None.Contains("write"), "the check may only read");
            Assert.That(publish, Does.Contain("core-version: ${{ steps.versions.outputs.core }}"));
            Assert.That(publish, Does.Contain("testing-version: ${{ steps.versions.outputs.testing }}"));
            Assert.That(publish, Does.Contain(
                    "git -c versionsort.suffix=- tag --points-at HEAD --list \"$1-*\" --sort=-v:refname"),
                "this commit's newest tag");
            Assert.That(publish, Does.Contain(
                    "git -c versionsort.suffix=- tag --merged HEAD --list \"$1-*\" --sort=-v:refname"),
                "or the newest before it");
        });
    }

    /// <summary>
    /// The eval routes' and the replay helper's versions are named as the engine's are, and handed to the check as a
    /// pair, which may only read.
    /// </summary>
    [Test]
    public void TheEvalPair_IsNamed_AndHandedToTheCheck()
    {
        var publish = ReadJobLines("publish");
        var consume = ReadJobLines("consume");

        Assert.Multiple(() =>
        {
            Assert.That(publish, Does.Contain("evals=$(newest LouisAgent.Api.Evals)"));
            Assert.That(publish, Does.Contain("evals_testing=$(newest LouisAgent.Api.Evals.Testing)"));
            Assert.That(publish, Does.Contain("echo \"evals=$evals\" >> \"$GITHUB_OUTPUT\"")
                .And.Contain("echo \"evals-testing=$evals_testing\" >> \"$GITHUB_OUTPUT\""));
            Assert.That(publish, Does.Contain("evals-version: ${{ steps.versions.outputs.evals }}"));
            Assert.That(publish, Does.Contain("evals-testing-version: ${{ steps.versions.outputs.evals-testing }}"));
            Assert.That(consume, Does.Contain("evals-version: ${{ needs.publish.outputs.evals-version }}"));
            Assert.That(consume, Does.Contain(
                "evals-testing-version: ${{ needs.publish.outputs.evals-testing-version }}"));
        });
    }

    /// <summary>
    /// Before the replay helper's first tag neither eval version goes, the old design's routes at 0.1.0 being no half
    /// of the pair; once one of the two is tagged on this commit or before it, a release without the other stops
    /// before anything is pushed.
    /// </summary>
    [Test]
    public void AHalfPair_StopsTheRelease_BeforeThePush()
    {
        var lines = ReadLines();
        int old = lines.IndexOf("if [ \"$evals\" = \"0.1.0\" ]; then");
        int neither = lines.IndexOf("if [ -z \"$evals\" ] && [ -z \"$evals_testing\" ]; then");
        int half = lines.IndexOf("elif [ -z \"$evals\" ] || [ -z \"$evals_testing\" ]; then");
        int named = lines.IndexOf("- name: Name the versions the check restores");
        int push = lines.IndexOf("- name: Push them to GitHub Packages");

        Assert.Multiple(() =>
        {
            Assert.That(old, Is.Positive.And.LessThan(neither), "the old routes are set aside first");
            Assert.That(lines.ElementAtOrDefault(old + 1), Is.EqualTo("evals=\"\""), "as no version");
            Assert.That(neither, Is.Positive.And.LessThan(half), "neither is let through");
            Assert.That(lines.ElementAtOrDefault(half + 1), Does.Contain("::error::LouisAgent.Api.Evals"));
            Assert.That(lines.ElementAtOrDefault(half + 2), Is.EqualTo("exit 1"), "a half pair fails the run");
            Assert.That(named, Is.Positive.And.LessThan(push), "the versions are named before the push");
        });
    }
}
