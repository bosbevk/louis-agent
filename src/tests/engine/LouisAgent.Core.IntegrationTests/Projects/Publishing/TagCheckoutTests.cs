namespace LouisAgent.Core.IntegrationTests.Projects.Publishing;

/// <summary>
/// The publish workflow's step that tags its own checkout, run as GitHub runs it: the step's own script, in a
/// throwaway repository. Whatever is tagged there is packed, so it leaves the finder's releases on the commit and
/// nothing else.
/// </summary>
[Category("Integration")]
public class TagCheckoutTests
{
    private const string StepName = "Tag this checkout with what the run releases";

    private ReleaseRepository? _repository;

    private ReleaseRepository Repository => _repository!;

    /// <summary>A repository of the test's own, on a commit with no release tag yet.</summary>
    [SetUp]
    public void MakeTheRepository()
    {
        _repository = ReleaseRepository.Create();
        Repository.CommitOnMain();
    }

    /// <summary>The repository goes with the test.</summary>
    [TearDown]
    public void RemoveTheRepository() => _repository?.Dispose();

    /// <summary>
    /// A tag somebody put on the commit after the finder listed its releases is taken out of the checkout, so it isn't
    /// packed; one whose name only starts another release's is another tag.
    /// </summary>
    [Test]
    public void ATagTheFinderDidNotList_LeavesTheCheckout()
    {
        Repository.Tag("LouisAgent.C-0.11.0");
        Repository.Tag("LouisAgent.A-0.2.0");

        AssertTagged("LouisAgent.A-0.2.0-beta.1 LouisAgent.C-0.10.1");
    }

    /// <summary>A person's tag the finder listed stays, beside the tags the run makes for the rest.</summary>
    [Test]
    public void AHandTagTheFinderListed_Stays()
    {
        Repository.Tag("LouisAgent.A-0.2.0");

        AssertTagged("LouisAgent.A-0.2.0 LouisAgent.B-0.1.1");
    }

    /// <summary>Runs the step for these releases and holds the commit's tags to them, no more and no fewer.</summary>
    private void AssertTagged(string releases)
    {
        var run = Repository.RunStep(WorkflowStep.ReadScript(StepName), releases);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Repository.ReadTagsOnTheCommit(), Is.EqualTo(releases.Split(' ')));
        });
    }
}
