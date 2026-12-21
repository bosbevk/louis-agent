using YamlDotNet.RepresentationModel;

namespace LouisAgent.Core.IntegrationTests.Projects;

/// <summary>
/// The publish workflow's check that no version it is about to push is on the feed already, run as GitHub runs it:
/// the step's own script, read out of the workflow. A version there with no tag is an earlier run's that never tagged
/// it, and pushing past it would tag the wrong commit.
/// </summary>
[Category("Integration")]
public class FeedCheckTests
{
    private const string Workflow = ".github/workflows/publish-packages.yml";
    private const string StepName = "Check no version is on the feed without its tag";

    private const string First = "LouisAgent.A-0.1.1";
    private const string Second = "LouisAgent.C.Evals-0.2.0";
    private const string Third = "LouisAgent.D-0.3.0";

    /// <summary>In place of a status, that GitHub gives no answer at all.</summary>
    private const int NoAnswer = 0;

    private StandInGitHub? _gitHub;

    private StandInGitHub GitHub => _gitHub!;

    /// <summary>A GitHub of the test's own, with no answers yet.</summary>
    [SetUp]
    public void StandInForGitHub() => _gitHub = StandInGitHub.Create();

    /// <summary>The stand-in goes with the test.</summary>
    [TearDown]
    public void RemoveTheStandIn() => _gitHub?.Dispose();

    /// <summary>
    /// Every version on the feed already is named, and only those, with the order to recover in: the earlier run's
    /// failed jobs first, then all of this one's.
    /// </summary>
    [Test]
    public void AVersionOnTheFeedAlready_StopsTheRun_NamingItAndTheWayBack()
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.1\n0.1.0");
        GitHub.Answer(ReadVersions("LouisAgent.C.Evals"), 200, "0.1.0");
        GitHub.Answer(ReadVersions("LouisAgent.D"), 200, "0.3.0");

        var run = CheckTheFeed($"{First} {Second} {Third}");
        int earlier = run.Output.IndexOf("Re-run failed jobs", StringComparison.Ordinal);
        int thisOne = run.Output.IndexOf("Re-run all jobs", StringComparison.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Does.Contain("::error::").And.Contain($"{First} {Third}"));
            Assert.That(run.Output, Does.Not.Contain(Second), "a version that isn't there is not named");
            Assert.That(earlier, Is.Positive.And.LessThan(thisOne), "the earlier run first, then this one");
        });
    }

    /// <summary>
    /// Versions the feed doesn't hold go on, those of a package it has never seen too; a version that only looks alike
    /// is another version.
    /// </summary>
    [Test]
    public void NewVersions_GoOn()
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.10\n0.1.1-beta.1\n10.1.1\n0.101\n0.1.0");
        GitHub.Answer(ReadVersions("LouisAgent.C.Evals"), 404);

        var run = CheckTheFeed($"{First} {Second}");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            Assert.That(GitHub.Requests,
                Is.EqualTo(new[] { ReadVersions("LouisAgent.A"), ReadVersions("LouisAgent.C.Evals") }));
        });
    }

    /// <summary>
    /// Only a 404 means there is no such package. Any other answer, or none at all, stops the run, naming the package
    /// the feed didn't tell of.
    /// </summary>
    [TestCase(500, "HTTP 500")]
    [TestCase(403, "HTTP 403")]
    [TestCase(NoAnswer, "no answer")]
    public void AFeedThatDoesNotSay_StopsTheRun(int status, string reason)
    {
        if (status != NoAnswer) GitHub.Answer(ReadVersions("LouisAgent.A"), status);

        var run = CheckTheFeed(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Does.Contain("::error::").And.Contain("LouisAgent.A ").And.Contain(reason));
        });
    }

    /// <summary>The request that lists a package's versions on the feed.</summary>
    private static string ReadVersions(string package) =>
        $"GET users/bosbevk/packages/nuget/{package}/versions?per_page=100";

    /// <summary>Runs the step's script for these releases, with <c>bash -e</c>, GitHub's own way with a script.</summary>
    private ScriptRun CheckTheFeed(string releases)
    {
        string script = GitHub.WriteScript(ReadTheStep());
        var environment = new Dictionary<string, string> { ["RELEASES"] = releases };
        return GitHub.Run(script, environment, "-e");
    }

    /// <summary>The script of the publish job's step, as the workflow holds it.</summary>
    private static string ReadTheStep()
    {
        var stream = new YamlStream();
        using var reader = new StringReader(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, Workflow)));
        stream.Load(reader);

        var steps = (YamlSequenceNode)stream.Documents[0].RootNode["jobs"]["publish"]["steps"];
        var step = steps.OfType<YamlMappingNode>()
            .FirstOrDefault(step => step.Children.TryGetValue("name", out var name) && name.ToString() == StepName);
        if (step is null) Assert.Fail($"the publish job has no step \"{StepName}\"");
        return ((YamlScalarNode)step!["run"]).Value!;
    }
}
