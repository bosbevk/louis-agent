namespace LouisAgent.Core.IntegrationTests.Projects.Publishing;

/// <summary>
/// The publish workflow's step that names the versions the check from outside restores, run as GitHub runs it: the
/// step's own script, in a throwaway repository. Each is the package's newest tag on the commit, or else its newest
/// before it.
/// </summary>
[Category("Integration")]
public class VersionsToCheckTests
{
    private const string StepName = "Name the versions the check restores";

    private ReleaseRepository? _repository;

    private ReleaseRepository Repository => _repository!;

    /// <summary>A repository of the test's own.</summary>
    [SetUp]
    public void MakeTheRepository() => _repository = ReleaseRepository.Create();

    /// <summary>The repository goes with the test.</summary>
    [TearDown]
    public void RemoveTheRepository() => _repository?.Dispose();

    /// <summary>
    /// Of the tags before the commit the newest version is named: a release over its own pre-release, and a later
    /// pre-release over a release.
    /// </summary>
    [TestCase("0.4.0-beta.1", "0.4.0", "0.4.0")]
    [TestCase("0.4.0", "0.5.0-beta.1", "0.5.0-beta.1")]
    public void TheNewestVersionBeforeTheCommit_IsNamed(string first, string second, string newest)
    {
        Repository.Tag($"LouisAgent.Core-{first}");
        Repository.Tag($"LouisAgent.Core-{second}");
        Repository.CommitOnMain();

        AssertCoreIs(newest);
    }

    /// <summary>Of several tags on the commit itself the newest version is named, in the same order.</summary>
    [TestCase("0.4.0-beta.1", "0.4.0", "0.4.0")]
    [TestCase("0.4.0", "0.5.0-beta.1", "0.5.0-beta.1")]
    public void TheNewestVersionOnTheCommit_IsNamed(string first, string second, string newest)
    {
        Repository.CommitOnMain();
        Repository.Tag($"LouisAgent.Core-{first}");
        Repository.Tag($"LouisAgent.Core-{second}");

        AssertCoreIs(newest);
    }

    /// <summary>Runs the step and holds it to hand on this version of the engine.</summary>
    private void AssertCoreIs(string version)
    {
        var run = Repository.RunStep(WorkflowStep.ReadScript(StepName));

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Output + run.Error);
            Assert.That(Repository.ReadStepOutputs(), Does.Contain($"core={version}"));
        });
    }
}
