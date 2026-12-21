namespace LouisAgent.Core.IntegrationTests.Projects;

/// <summary>
/// The script that says what a run of the publish workflow releases. Given <c>--tags</c> it lists the release tags on
/// the commit, and in every mode it releases nothing from a commit origin/main doesn't hold, or under a tag that isn't
/// a release's name.
/// </summary>
[Category("Integration")]
public class FindReleasesTests
{
    /// <summary>The mode a hand tag's run takes: the releases are the tags on the commit.</summary>
    private const string TagMode = "--tags";

    /// <summary>A tag whose name a shell would read as more than text.</summary>
    private const string CraftedTag = "LouisAgent.C-1.0.0$x";

    private ReleaseRepository? _repository;

    private ReleaseRepository Repository => _repository!;

    /// <summary>A repository of the test's own, released up to where origin/main stands.</summary>
    [SetUp]
    public void MakeTheRepository() => _repository = ReleaseRepository.Create();

    /// <summary>The repository goes with the test.</summary>
    [TearDown]
    public void RemoveTheRepository() => _repository?.Dispose();

    /// <summary>Every release tag on the commit is listed, a pre-release too, on one line; the older ones aren't.</summary>
    [Test]
    public void TheTagMode_ListsTheReleasesTaggedOnTheCommit()
    {
        Repository.CommitOnMain();
        Repository.Tag("LouisAgent.C-0.11.0");
        Repository.Tag("LouisAgent.A-0.2.0-beta.1");

        var run = Repository.FindReleases(TagMode);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Is.EqualTo("LouisAgent.A-0.2.0-beta.1 LouisAgent.C-0.11.0\n"));
        });
    }

    /// <summary>A commit origin/main doesn't hold releases nothing, in either mode, and the reason is said.</summary>
    [TestCase(TagMode)]
    [TestCase(null)]
    public void ACommitMainDoesNotHold_ReleasesNothing(string? mode)
    {
        Repository.CommitOffMain();
        Repository.Tag("LouisAgent.C-0.11.0");

        var run = Repository.FindReleases(mode);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Is.Empty);
            Assert.That(run.Error, Does.Contain("origin/main does not hold"));
        });
    }

    /// <summary>A tag that isn't a release's name stops the run, naming it, and nothing is listed, not even the good one.</summary>
    [Test]
    public void ATagThatIsNotAReleasesName_StopsTheRun()
    {
        Repository.CommitOnMain();
        Repository.Tag("LouisAgent.C-0.11.0");
        Repository.Tag(CraftedTag);

        var run = Repository.FindReleases(TagMode);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Is.Empty);
            Assert.That(run.Error, Does.Contain($"'{CraftedTag}' is not a release tag"));
        });
    }
}
