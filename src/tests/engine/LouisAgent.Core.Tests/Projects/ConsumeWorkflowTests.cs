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

    /// <summary>The job that restores the eval packages from the feed and replays an eval with them.</summary>
    private const string EvalJob = "evals";

    /// <summary>Its lines as written; none when the file isn't there, so each test fails on what it holds.</summary>
    private static string[] ReadRawLines() => File.Exists(WorkflowPath) ? File.ReadAllLines(WorkflowPath) : [];

    /// <summary>Its lines, trimmed.</summary>
    private static List<string> ReadLines() => [.. ReadRawLines().Select(line => line.Trim())];

    /// <summary>
    /// The lines the eval job writes into its nuget.config: the framework's packages from the framework's feed alone,
    /// everything else from nuget.org, which the nugetconfig template names <c>nuget</c>.
    /// </summary>
    private static readonly string[] SourceMapping =
    [
        "<packageSourceMapping>",
        "<packageSource key=\"framework\">",
        "<package pattern=\"LouisAgent.*\" />",
        "</packageSource>",
        "<packageSource key=\"nuget\">",
        "<package pattern=\"*\" />",
        "</packageSource>",
        "</packageSourceMapping>"
    ];

    /// <summary>The line that writes the mapping into the eval job's nuget.config, before its closing tag.</summary>
    private const string MappingWriter =
        """MAPPING="$mapping" awk '/<\/configuration>/ { print ENVIRON["MAPPING"] } { print }' nuget.config > mapped""";

    /// <summary>A job's lines as written: the ones under its two-space key, up to the next job's.</summary>
    private static IEnumerable<string> ReadRawJobLines(string job) =>
        ReadRawLines().SkipWhile(line => line != $"  {job}:").Skip(1).TakeWhile(line => !IsJobKey(line));

    /// <summary>A job's trimmed lines.</summary>
    private static List<string> ReadJobLines(string job) => [.. ReadRawJobLines(job).Select(line => line.Trim())];

    /// <summary>
    /// A job's trimmed lines cut at each of its steps, the job's own lines before its first step coming first, so a
    /// key set for the whole job counts as a part of its own.
    /// </summary>
    private static List<List<string>> SplitIntoSteps(string job)
    {
        var parts = new List<List<string>> { new() };
        foreach (string line in ReadRawJobLines(job))
        {
            // A step opens at the steps' own column, six spaces in, and no deeper.
            if (line.StartsWith("      - ")) parts.Add([]);
            parts[^1].Add(line.Trim());
        }

        return parts;
    }

    /// <summary>A job's own key line: indented two spaces under <c>jobs:</c>, and no deeper.</summary>
    private static bool IsJobKey(string line) =>
        line.StartsWith("  ") && !line.StartsWith("   ") && line.Trim() != "";

    /// <summary>
    /// The lines of its shell scripts: each <c>run:</c> line, and the lines under it that are indented deeper.
    /// </summary>
    private static List<string> ReadRunLines()
    {
        var run = new List<string>();
        int? runIndent = null;
        foreach (string line in ReadRawLines())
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
        var lines = ReadLines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("workflow_dispatch:").And.Contain("workflow_call:"));
            Assert.That(lines, Has.None.StartsWith("pull_request:"));
            Assert.That(lines.Count(line => line == "version:"), Is.EqualTo(2), "the engine's version, each way");
            Assert.That(lines.Count(line => line == "testing-version:"), Is.EqualTo(2), "the helpers', each way");
            Assert.That(lines.Count(line => line == "evals-version:"), Is.EqualTo(2), "the evals', each way");
            Assert.That(lines.Count(line => line == "evals-testing-version:"), Is.EqualTo(2), "the replay's, each way");
            Assert.That(lines.Count(line => line == "type: string"), Is.EqualTo(4), "a call passes them as text");
        });
    }

    /// <summary>
    /// The two eval versions are a pair a person may leave out: empty unless given, by hand and in a call, so a run
    /// before the first eval release checks the engine alone.
    /// </summary>
    [Test]
    public void TheEvalVersions_AreEmptyUnlessGiven()
    {
        var lines = ReadLines();

        Assert.Multiple(() =>
        {
            Assert.That(lines.Count(line => line == "default: ''"), Is.EqualTo(4), "both empty, each way");
            Assert.That(lines.Count(line => line == "required: false"), Is.EqualTo(2), "a call may leave both out");
        });
    }

    /// <summary>
    /// The eval check is a job of its own, run when either version is given, so a half pair reaches its refusal and
    /// only a run with neither shows the job as skipped.
    /// </summary>
    [Test]
    public void TheEvalCheck_IsItsOwnJob_RunWhenEitherVersionIsGiven()
    {
        var job = ReadJobLines(EvalJob);

        Assert.Multiple(() =>
        {
            Assert.That(job, Is.Not.Empty, "the workflow has its eval job");
            Assert.That(job.FirstOrDefault(line => line.StartsWith("if:")),
                Is.EqualTo("if: inputs.evals-version != '' || inputs.evals-testing-version != ''"));
            Assert.That(job, Has.None.Contains("actions/checkout"), "it knows only the feed");
        });
    }

    /// <summary>
    /// Its first step refuses a half pair, naming both versions, and checks every version it writes into the project
    /// against a version's exact shape before the project is written.
    /// </summary>
    [Test]
    public void TheEvalJob_RefusesAHalfPair_AndChecksEachVersionFirst()
    {
        var job = ReadJobLines(EvalJob);
        var steps = job.Where(line => line.StartsWith("- ")).ToList();
        int pair = job.IndexOf("if [ -z \"$EVALS_VERSION\" ] || [ -z \"$EVALS_TESTING_VERSION\" ]; then");
        int project = job.IndexOf("cat > Night.Tests.csproj <<EOF");

        Assert.Multiple(() =>
        {
            Assert.That(steps.FirstOrDefault(), Does.StartWith("- name: Check the eval versions"), "the first step");
            Assert.That(pair, Is.Positive.And.LessThan(job.IndexOf(steps.ElementAtOrDefault(1) ?? "")),
                "the pair is checked in the first step");
            Assert.That(job.ElementAtOrDefault(pair + 1), Does.Contain("::error::evals-version and evals-testing"));
            Assert.That(job.ElementAtOrDefault(pair + 2), Is.EqualTo("exit 1"), "a half pair fails the run");
            foreach (string version in new[] { "VERSION", "TESTING_VERSION", "EVALS_VERSION", "EVALS_TESTING_VERSION" })
            {
                int check = job.FindIndex(line => line.StartsWith($"[[ \"${version}\" =~ {VersionShape} ]] ||"));
                Assert.That(check, Is.Positive.And.LessThan(project), $"{version} is checked before it is written");
            }
        });
    }

    /// <summary>
    /// The eval project pins the engine and the test helpers at the versions that stand, as a product does, beside the
    /// two eval packages at the versions given, each reaching the job through the environment.
    /// </summary>
    [Test]
    public void TheEvalProject_PinsTheEngineAndItsHelpers_BesideTheEvalPackages()
    {
        var job = ReadJobLines(EvalJob);

        Assert.Multiple(() =>
        {
            Assert.That(job, Does.Contain("EVALS_VERSION: ${{ inputs.evals-version }}")
                .And.Contain("EVALS_TESTING_VERSION: ${{ inputs.evals-testing-version }}"));
            Assert.That(job, Does.Contain("<PackageReference Include=\"LouisAgent.Core\" Version=\"$VERSION\" />"));
            Assert.That(job, Does.Contain(
                "<PackageReference Include=\"LouisAgent.Testing\" Version=\"$TESTING_VERSION\" />"));
            Assert.That(job, Does.Contain(
                "<PackageReference Include=\"LouisAgent.Api.Evals\" Version=\"$EVALS_VERSION\" />"));
            Assert.That(job, Does.Contain(
                "<PackageReference Include=\"LouisAgent.Api.Evals.Testing\" Version=\"$EVALS_TESTING_VERSION\" />"));
        });
    }

    /// <summary>
    /// After the restore, in a step of their own, each of the four eval packages is found as a package at its own
    /// version: the first release's as they were tagged, a later release's two the project names at the versions given
    /// and the other two at the versions those declare.
    /// </summary>
    [Test]
    public void TheFourEvalPackages_AreFound_EachAtItsOwnVersion()
    {
        var job = ReadJobLines(EvalJob);
        var steps = SplitIntoSteps(EvalJob);
        const string firstRelease = "if [ \"$EVALS_VERSION/$EVALS_TESTING_VERSION\" = \"0.2.0/0.1.0\" ]; then";
        int first = job.IndexOf(firstRelease);
        int restoreStep = steps.FindIndex(step => step.Contains("dotnet restore"));
        int readStep = steps.FindIndex(step => step.Contains(firstRelease));

        Assert.Multiple(() =>
        {
            Assert.That(restoreStep, Is.Positive.And.LessThan(readStep), "the packages are read in a later step");
            Assert.That(job.Skip(first + 1).Take(2), Is.EqualTo(new[] { "evals=0.2.0", "contracts=0.1.0" }));
            Assert.That(job,
                Does.Contain("evals=$(declared LouisAgent.Api.Evals \"$EVALS_VERSION\" LouisAgent.Evals)"));
            Assert.That(job, Does.Contain(
                "contracts=$(declared LouisAgent.Evals \"$evals\" LouisAgent.Evals.Contracts)"));
            Assert.That(job, Has.Some.Contains(".targets[][$package].dependencies[$dependency]"), "as declared");
            Assert.That(job, Has.Some.Contains(".libraries[$library].type"), "each read with its type");
            Assert.That(job, Has.Some.Contains("[ \"$type\" = \"package\" ] ||"), "which must be a package");
            Assert.That(job, Does.Contain("expect LouisAgent.Api.Evals \"$EVALS_VERSION\"")
                .And.Contain("expect LouisAgent.Api.Evals.Testing \"$EVALS_TESTING_VERSION\"")
                .And.Contain("expect LouisAgent.Evals \"$evals\"")
                .And.Contain("expect LouisAgent.Evals.Contracts \"$contracts\""));
        });
    }

    /// <summary>
    /// Before the eval job restores, it maps the framework's packages to the framework's feed alone and everything else to
    /// nuget.org, so a package named like ours on nuget.org can't stand in for it.
    /// </summary>
    [Test]
    public void TheEvalJob_RestoresTheFrameworksPackages_FromTheFeedAlone()
    {
        var restore = SplitIntoSteps(EvalJob).FirstOrDefault(step => step.Contains("dotnet restore")) ?? [];
        int source = restore.FindIndex(line =>
            line.StartsWith(
                "dotnet nuget add source https://nuget.pkg.github.com/bosbevk/index.json --name framework"));
        int mapping = restore.IndexOf(SourceMapping[0]);
        int written = restore.IndexOf(MappingWriter);
        int restored = restore.IndexOf("dotnet restore");

        Assert.Multiple(() =>
        {
            Assert.That(source, Is.Not.Negative, "the restore's step adds the framework's feed");
            Assert.That(mapping, Is.GreaterThan(source), "and maps its packages after");
            Assert.That(restore.Skip(mapping).Take(SourceMapping.Length), Is.EqualTo(SourceMapping));
            Assert.That(written, Is.GreaterThan(mapping), "the mapping goes into nuget.config, before its end");
            Assert.That(restore.ElementAtOrDefault(written + 1), Is.EqualTo("mv mapped nuget.config"));
            Assert.That(restored, Is.GreaterThan(written + 1), "before the restore");
        });
    }

    /// <summary>
    /// Only the restore's step holds the run's token: the reads of what was restored and the eval's tests run in a step
    /// with none, and restore nothing again.
    /// </summary>
    [Test]
    public void TheEvalJob_TestsWithNoToken_AndNoRestore()
    {
        var steps = SplitIntoSteps(EvalJob);
        var withToken = steps.Where(step => step.Any(line => line.Contains("TOKEN"))).ToList();
        var tests = ReadJobLines(EvalJob).Where(line => line.StartsWith("dotnet test")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(withToken, Has.Count.EqualTo(1), "one step of the eval job holds the token");
            Assert.That(withToken.FirstOrDefault(), Does.Contain("dotnet restore"), "the restore's");
            Assert.That(withToken.FirstOrDefault(), Has.None.StartsWith("dotnet test"), "and runs no test");
            Assert.That(tests, Has.Count.EqualTo(2), "the recording and the replay");
            Assert.That(tests, Is.All.Contains(" --no-restore "), "each restores nothing again");
        });
    }

    /// <summary>
    /// The restore's step ends by taking the framework's feed out of nuget.config, its stored token with it, so no
    /// later step can read the token from the file.
    /// </summary>
    [Test]
    public void TheEvalJob_RestoreStep_EndsByRemovingTheFeedAndItsToken()
    {
        var restore = SplitIntoSteps(EvalJob).FirstOrDefault(step => step.Contains("dotnet restore")) ?? [];
        // Its commands only: a comment at the steps' column introduces the next step, though it is read with this.
        var commands = restore.Where(line => line.Length > 0 && !line.StartsWith('#')).ToList();
        int restored = commands.IndexOf("dotnet restore");

        Assert.Multiple(() =>
        {
            Assert.That(commands.LastOrDefault(),
                Is.EqualTo("dotnet nuget remove source framework --configfile nuget.config"),
                "the step's last command");
            Assert.That(restored, Is.Not.Negative.And.LessThan(commands.Count - 1), "after the restore");
        });
    }

    /// <summary>
    /// The project's recording and its replay run as two processes, recording first, and the job ends by showing each
    /// passed a test, since a filter that matches nothing passes too.
    /// </summary>
    [Test]
    public void TheEvalJob_RecordsThenReplays_AndShowsItsTestsRan()
    {
        var job = ReadJobLines(EvalJob);
        int record = job.FindIndex(line =>
            line.StartsWith("dotnet test") && line.Contains("Name=RecordsALiveRun_AndReplaysItThroughTheRoutes"));
        int replay = job.FindIndex(line =>
            line.StartsWith("dotnet test") && line.Contains("Name=ReplaysTheRecordingOnDisk_WithNoModel"));
        int evidence = job.FindIndex(line => line.Contains("::error::The eval tests passed no test in a run"));

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.Positive.And.LessThan(replay), "the recording runs first, in a process of its own");
            Assert.That(job.ElementAtOrDefault(record), Does.Contain(
                "--logger trx --results-directory \"$RUNNER_TEMP/night-record\""));
            Assert.That(job.ElementAtOrDefault(replay), Does.Contain(
                "--logger trx --results-directory \"$RUNNER_TEMP/night-replay\""));
            Assert.That(job, Has.Some.Contains("'passed=\"[0-9]+\"'"), "the passed counters are summed");
            Assert.That(job.Skip(replay + 1).ToList(), Does.Contain("recorded=$(passed \"$RUNNER_TEMP/night-record\")")
                .And.Contain("replayed=$(passed \"$RUNNER_TEMP/night-replay\")"), "each run is counted after both");
            Assert.That(job, Does.Contain("if [ \"$recorded\" -eq 0 ] || [ \"$replayed\" -eq 0 ]; then"));
            Assert.That(evidence, Is.GreaterThan(replay), "a count of none is named");
            Assert.That(job.ElementAtOrDefault(evidence + 1), Is.EqualTo("exit 1"), "and fails the job");
        });
    }

    /// <summary>
    /// The night project's keyed session must open: a refusal, a missing route or a server error each fail it, so a
    /// package that can't open a session never passes.
    /// </summary>
    [Test]
    public void TheNightTest_AssertsTheKeyedSessionOpens()
    {
        var job = ReadJobLines(EvalJob);
        int opened = job.FindIndex(line => line.StartsWith("using var opened = await OpenSessionAsync("));
        var check = job.Skip(opened + 1).Take(3).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(opened, Is.Positive, "the night test opens a keyed session");
            Assert.That(check.FirstOrDefault(), Does.Contain("opened.IsSuccessStatusCode, Is.True"),
                "anything but a success fails it");
            Assert.That(check, Has.None.Contains("Is.Not.EqualTo(HttpStatusCode"), "not only two statuses are refused");
            Assert.That(check, Has.Some.Contains("opened.Content.ReadAsStringAsync()"), "the body is the message");
        });
    }

    /// <summary>It may read packages and nothing more, and its only key is the run's own token.</summary>
    [Test]
    public void ItReadsPackages_WithTheRunsTokenAlone()
    {
        var lines = ReadLines();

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
        var lines = ReadLines();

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
        var lines = ReadLines();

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
        var run = ReadRunLines();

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
        var lines = ReadLines();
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
