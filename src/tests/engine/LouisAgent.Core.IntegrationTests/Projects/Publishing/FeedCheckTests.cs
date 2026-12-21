namespace LouisAgent.Core.IntegrationTests.Projects.Publishing;

/// <summary>
/// The publish workflow's check that no version it is about to push is on the feed already from another commit, run as
/// GitHub runs it: the step's own script, read out of the workflow. The push would skip such a version, and this
/// commit's tag would then claim a package built from the other one.
/// </summary>
[Category("Integration")]
public class FeedCheckTests
{
    private const string StepName = "Check no version is on the feed from another commit";

    private const string First = "LouisAgent.A-0.1.1";
    private const string Second = "LouisAgent.C.Evals-0.2.0";
    private const string Third = "LouisAgent.D-0.3.0";

    private const string ThisCommit = "1111111111111111111111111111111111111111";
    private const string OtherCommit = "2222222222222222222222222222222222222222";
    private const string AnotherCommit = "3333333333333333333333333333333333333333";

    private const string DownloadFirst =
        "GET https://nuget.pkg.github.com/bosbevk/download/louisagent.a/0.1.1/louisagent.a.0.1.1.nupkg";

    private const string DownloadThird =
        "GET https://nuget.pkg.github.com/bosbevk/download/louisagent.d/0.3.0/louisagent.d.0.3.0.nupkg";

    /// <summary>What the feed's token is, which nothing the step writes may hold.</summary>
    private const string Token = "a-token-nobody-may-read";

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
    /// Every version on the feed from another commit is named with that commit, and only those, with the order to
    /// recover in: the other commit's failed jobs first, then all of this one's.
    /// </summary>
    [Test]
    public void AVersionFromAnotherCommit_StopsTheRun_NamingItAndTheWayBack()
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.1\n0.1.0");
        GitHub.AnswerPackage(DownloadFirst, Nuspec(OtherCommit));
        GitHub.Answer(ReadVersions("LouisAgent.C.Evals"), 200, "0.1.0");
        GitHub.Answer(ReadVersions("LouisAgent.D"), 200, "0.3.0");
        GitHub.AnswerPackage(DownloadThird, Nuspec(AnotherCommit));

        var run = CheckTheFeed($"{First} {Second} {Third}");
        int theOther = run.Output.IndexOf("Re-run failed jobs", StringComparison.Ordinal);
        int thisOne = run.Output.IndexOf("Re-run all jobs", StringComparison.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Does.Contain("::error::")
                .And.Contain($"{First} from {OtherCommit}").And.Contain($"{Third} from {AnotherCommit}"));
            Assert.That(run.Output, Does.Not.Contain(Second), "a version that isn't there is not named");
            Assert.That(theOther, Is.Positive.And.LessThan(thisOne), "the other run first, then this one");
        });
    }

    /// <summary>
    /// A version this very commit put there goes on, as when a run is run again or a second tag on the commit started
    /// one of its own.
    /// </summary>
    [Test]
    public void AVersionFromThisCommit_GoesOn()
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.1");
        GitHub.AnswerPackage(DownloadFirst, Nuspec(ThisCommit));

        var run = CheckTheFeed(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            Assert.That(GitHub.Requests, Is.EqualTo(new[] { ReadVersions("LouisAgent.A"), DownloadFirst }),
                "the package itself was asked");
        });
    }

    /// <summary>A package that doesn't say which commit it is from stops the run, naming it.</summary>
    [TestCase("<package><metadata><id>LouisAgent.A</id></metadata></package>")]
    [TestCase("""<package><metadata><repository type="git" commit="" /></metadata></package>""")]
    public void APackageWithNoCommit_StopsTheRun(string nuspec)
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.1");
        GitHub.AnswerPackage(DownloadFirst, nuspec);

        AssertStops($"{First} is on the feed already, and its package names no commit");
    }

    /// <summary>A download that isn't a package names no commit either, so it stops the run the same way.</summary>
    [Test]
    public void ADownloadThatIsNoPackage_StopsTheRun()
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.1");
        GitHub.Answer(DownloadFirst, 200, "a page about something else");

        AssertStops($"{First} is on the feed already, and its package names no commit");
    }

    /// <summary>A package that can't be downloaded stops the run, naming it, since its commit isn't known.</summary>
    [Test]
    public void ADownloadThatFails_StopsTheRun()
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.1");

        AssertStops($"{First} is on the feed already, and its package could not be downloaded");
    }

    /// <summary>The token that opens the feed is in nothing the step writes, whether it goes on or stops.</summary>
    [TestCase(ThisCommit)]
    [TestCase(OtherCommit)]
    public void TheToken_IsNeverWritten(string commit)
    {
        GitHub.Answer(ReadVersions("LouisAgent.A"), 200, "0.1.1");
        GitHub.AnswerPackage(DownloadFirst, Nuspec(commit));

        var run = CheckTheFeed(First);

        Assert.Multiple(() =>
        {
            Assert.That(GitHub.Requests, Does.Contain(DownloadFirst), "the token was used");
            Assert.That(run.Output, Does.Not.Contain(Token));
            Assert.That(run.Error, Does.Not.Contain(Token));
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

    /// <summary>A package's nuspec as the SDK writes it, built from this commit.</summary>
    private static string Nuspec(string commit) =>
        $"""
         <?xml version="1.0" encoding="utf-8"?>
         <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
           <metadata>
             <id>LouisAgent.A</id>
             <repository type="git" url="https://github.com/bosbevk/louis-agent" commit="{commit}" />
           </metadata>
         </package>
         """;

    /// <summary>Runs the check for the first release and holds it to fail with this error.</summary>
    private void AssertStops(string error)
    {
        var run = CheckTheFeed(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Does.Contain($"::error::{error}"), run.Error);
        });
    }

    /// <summary>Runs the step's script for these releases, with <c>bash -e</c>, as GitHub does.</summary>
    private ScriptRun CheckTheFeed(string releases)
    {
        string script = GitHub.WriteScript(WorkflowStep.ReadScript(StepName));
        var environment = new Dictionary<string, string>
        {
            ["RELEASES"] = releases,
            ["GH_TOKEN"] = Token,
            ["GITHUB_ACTOR"] = "somebody",
            ["GITHUB_SHA"] = ThisCommit,
            ["RUNNER_TEMP"] = GitHub.Temp
        };
        return GitHub.Run(script, environment, "-e");
    }
}
