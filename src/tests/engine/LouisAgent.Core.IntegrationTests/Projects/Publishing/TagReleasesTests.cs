namespace LouisAgent.Core.IntegrationTests.Projects.Publishing;

/// <summary>
/// The script that tags a commit with what the publish workflow put on the feed. It makes a missing tag, leaves one
/// that is on the commit already, and stops on anything else GitHub answers.
/// </summary>
[Category("Integration")]
public class TagReleasesTests
{
    /// <summary>Where the script is in this repository.</summary>
    private const string Script = ".github/scripts/tag-releases.sh";

    private const string First = "LouisAgent.A-0.1.1";
    private const string Second = "LouisAgent.C.Evals-0.2.0";

    private const string Commit = "1111111111111111111111111111111111111111";
    private const string OtherCommit = "2222222222222222222222222222222222222222";
    private const string TagObject = "3333333333333333333333333333333333333333";

    /// <summary>The request that makes a tag, whose name and commit are the fields it sends.</summary>
    private const string MakeATag = "POST repos/owner/repository/git/refs";

    /// <summary>The request that says what an annotated tag points at.</summary>
    private const string ReadTheTagObject = $"GET repos/owner/repository/git/tags/{TagObject}";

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

    /// <summary>Each release with no tag yet gets one, on the commit the run released from.</summary>
    [Test]
    public void AMissingTag_IsMadeOnTheCommit()
    {
        GitHub.Answer(ReadTag(First), 404);
        GitHub.Answer(ReadTag(Second), 404);
        GitHub.Answer(MakeATag, 201);

        var run = TagReleases($"{First} {Second}");

        string[] expected =
        [
            ReadTag(First), $"{MakeATag} ref=refs/tags/{First} sha={Commit}",
            ReadTag(Second), $"{MakeATag} ref=refs/tags/{Second} sha={Commit}"
        ];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(GitHub.Requests, Is.EqualTo(expected));
        });
    }

    /// <summary>
    /// A tag that is on the commit already is left as it is, so a run can be run again, and the releases behind it
    /// still get theirs.
    /// </summary>
    [Test]
    public void ATagOnTheCommitAlready_IsLeftAsItIs()
    {
        GitHub.Answer(ReadTag(First), 200, $"commit {Commit}");
        GitHub.Answer(ReadTag(Second), 404);
        GitHub.Answer(MakeATag, 201);

        var run = TagReleases($"{First} {Second}");

        string[] expected =
            [ReadTag(First), ReadTag(Second), $"{MakeATag} ref=refs/tags/{Second} sha={Commit}"];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(GitHub.Requests, Is.EqualTo(expected));
        });
    }

    /// <summary>A tag that is on another commit is never moved: it stops the run, which says where it is.</summary>
    [Test]
    public void ATagOnAnotherCommit_StopsTheRun_NamingIt()
    {
        GitHub.Answer(ReadTag(First), 200, $"commit {OtherCommit}");
        GitHub.Answer(MakeATag, 201);

        var run = TagReleases(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain($"{First} is on {OtherCommit}"));
            Assert.That(GitHub.Requests, Is.EqualTo(new[] { ReadTag(First) }), "nothing is made");
        });
    }

    /// <summary>
    /// Only a 404 means there is no tag. Any other answer to the question, or none at all, stops the run before a tag
    /// is made, naming it.
    /// </summary>
    [TestCase(500, "HTTP 500")]
    [TestCase(403, "HTTP 403")]
    [TestCase(NoAnswer, "no answer")]
    public void AnUnreadableTag_StopsTheRun(int status, string reason)
    {
        if (status != NoAnswer) GitHub.Answer(ReadTag(First), status);
        GitHub.Answer(MakeATag, 201);

        var run = TagReleases(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain(First).And.Contain(reason));
            Assert.That(GitHub.Requests, Is.EqualTo(new[] { ReadTag(First) }), "nothing is made");
        });
    }

    /// <summary>
    /// A tag is made only when GitHub says so: a refusal, a name taken in between or no answer stops the run.
    /// </summary>
    [TestCase(403, "HTTP 403")]
    [TestCase(422, "HTTP 422")]
    [TestCase(NoAnswer, "no answer")]
    public void ATagThatIsNotMade_StopsTheRun(int status, string reason)
    {
        GitHub.Answer(ReadTag(First), 404);
        if (status != NoAnswer) GitHub.Answer(MakeATag, status);

        var run = TagReleases(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain($"{First} was not made").And.Contain(reason));
        });
    }

    /// <summary>An annotated tag, as a person may put by hand, is followed to the commit it points at.</summary>
    [Test]
    public void AnAnnotatedTag_IsFollowedToItsCommit()
    {
        GitHub.Answer(ReadTag(First), 200, $"tag {TagObject}");
        GitHub.Answer(ReadTheTagObject, 200, $"commit {Commit}");

        var run = TagReleases(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(GitHub.Requests, Is.EqualTo(new[] { ReadTag(First), ReadTheTagObject }));
        });
    }

    /// <summary>
    /// An annotated tag for another commit, or one GitHub won't read, stops the run as a plain one does.
    /// </summary>
    [TestCase(200, $"{First} is on {OtherCommit}")]
    [TestCase(404, "HTTP 404")]
    public void AnAnnotatedTagNotOnTheCommit_StopsTheRun(int status, string reason)
    {
        GitHub.Answer(ReadTag(First), 200, $"tag {TagObject}");
        GitHub.Answer(ReadTheTagObject, status, $"commit {OtherCommit}");

        var run = TagReleases(First);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain(First).And.Contain(reason));
            Assert.That(GitHub.Requests, Is.EqualTo(new[] { ReadTag(First), ReadTheTagObject }), "nothing is made");
        });
    }

    /// <summary>With no releases handed to it, it stops: a run with nothing to release never gets this far.</summary>
    [Test]
    public void NoReleases_StopTheRun()
    {
        var run = TagReleases("");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain("RELEASES"));
        });
    }

    /// <summary>The request that says where a tag is.</summary>
    private static string ReadTag(string release) => $"GET repos/owner/repository/git/ref/tags/{release}";

    /// <summary>Runs the script for these releases, as the workflow's tag job does.</summary>
    private ScriptRun TagReleases(string releases)
    {
        string script = Path.Combine(TestPaths.RepoRoot, Script);
        if (!File.Exists(script)) Assert.Fail("tag-releases.sh is not there");

        var environment = new Dictionary<string, string>
        {
            ["RELEASES"] = releases,
            ["SHA"] = Commit,
            ["GITHUB_REPOSITORY"] = "owner/repository"
        };
        return GitHub.Run(script, environment);
    }
}
