namespace LouisAgent.Core.IntegrationTests.Projects;

/// <summary>
/// The script that says what a run of the publish workflow releases: the release tags on the commit and, for a merge,
/// the packages it changed with every package built on one, each at its next version. In every mode it releases nothing
/// from a commit origin/main doesn't hold, or under a tag that isn't a release's name.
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

    /// <summary>
    /// Every release tag on the commit is listed, a pre-release too, on one line; the older ones aren't.
    /// </summary>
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

        AssertStops(mode, "origin/main does not hold");
    }

    /// <summary>
    /// A tag that isn't a release's name stops the run, naming it, and nothing is listed, not even the good one.
    /// </summary>
    [Test]
    public void ATagThatIsNotAReleasesName_StopsTheRun()
    {
        Repository.CommitOnMain();
        Repository.Tag("LouisAgent.C-0.11.0");
        Repository.Tag(CraftedTag);

        AssertStops(TagMode, $"'{CraftedTag}' is not a release tag");
    }

    /// <summary>
    /// A package that changed is released, and no other, one version above its newest tag: 0.10.0 is newer than 0.9.0.
    /// </summary>
    [Test]
    public void AChangedPackage_IsReleasedAboveItsNewestTag()
    {
        Repository.CommitOnMain("fix(c): a repair", "LouisAgent.C/Change.cs");

        AssertReleases("LouisAgent.C-0.10.1");
    }

    /// <summary>Every package built on the changed one is released too, however many references lie between.</summary>
    [Test]
    public void EveryPackageBuiltOnAChangedOne_IsReleasedToo()
    {
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");

        AssertReleases("LouisAgent.A-0.1.1 LouisAgent.B-0.1.1 LouisAgent.D-0.1.1");
    }

    /// <summary>A build file every package is built with releases them all.</summary>
    [TestCase("Directory.Build.props")]
    [TestCase("Directory.Build.targets")]
    [TestCase("src/web/FrameworkSass.props")]
    public void ASharedBuildFile_ReleasesEveryPackage(string file)
    {
        Repository.CommitOnMain("fix: the build", file);

        AssertReleases(
            "LouisAgent.A-0.1.1 LouisAgent.B-0.1.1 LouisAgent.C-0.10.1 LouisAgent.C.Evals-0.1.1 LouisAgent.D-0.1.1");
    }

    /// <summary>
    /// What no package ships releases nothing, and that is no error: a doc, a test of a package, and a doc the project
    /// files link without packing it.
    /// </summary>
    [TestCase("docs/guide.md")]
    [TestCase("LouisAgent.A.Tests/ATests.cs")]
    [TestCase("docs/x.md")]
    public void AFileNoPackageShips_ReleasesNothing(string file)
    {
        Repository.CommitOnMain("feat: not for a package", file);

        AssertReleases("");
    }

    /// <summary>
    /// The commit's type says which number moves, read on the branch a merge brought in: a feature or a breaking
    /// change moves the minor, never to 1.0, and anything else the patch.
    /// </summary>
    [TestCase("fix(x): a repair", "0.1.1")]
    [TestCase("chore: a tidy-up", "0.1.1")]
    [TestCase("feat: something new", "0.2.0")]
    [TestCase("feat(x)!: something new that breaks", "0.2.0")]
    [TestCase("fix!: a repair that breaks", "0.2.0")]
    public void AMergedCommitsType_ChoosesTheVersion(string message, string version)
    {
        Repository.MergeIntoMain(message, "LouisAgent.B/Change.cs");

        AssertReleases($"LouisAgent.B-{version} LouisAgent.D-{version}");
    }

    /// <summary>
    /// From 1.0 on the mark of a breaking change isn't read: the type alone chooses, and a new major is a person's tag.
    /// </summary>
    [TestCase("feat!: something new that breaks", "1.1.0")]
    [TestCase("fix!: a repair that breaks", "1.0.1")]
    public void FromOneOn_ABreakingMarkIsNotRead(string message, string version)
    {
        Repository.Tag("LouisAgent.C-1.0.0");
        Repository.CommitOnMain(message, "LouisAgent.C/Change.cs");

        AssertReleases($"LouisAgent.C-{version}");
    }

    /// <summary>Each package's version comes from the commits that touch it, not another package's feature.</summary>
    [Test]
    public void EachPackage_IsVersionedByItsOwnCommits()
    {
        Repository.CommitOnMain("feat(c): something new", "LouisAgent.C/Change.cs");
        Repository.CommitOnMain("fix(b): a repair", "LouisAgent.B/Change.cs");

        AssertReleases("LouisAgent.B-0.1.1 LouisAgent.C-0.11.0 LouisAgent.D-0.1.1");
    }

    /// <summary>A package with no tag yet starts at 0.1.0.</summary>
    [Test]
    public void ANewPackage_StartsAtItsFirstVersion()
    {
        Repository.AddPackage("LouisAgent.E");

        AssertReleases("LouisAgent.E-0.1.0");
    }

    /// <summary>A package a person tagged on this commit is listed at that tag, and at no other version.</summary>
    [Test]
    public void APackageTaggedOnTheCommit_IsNotReleasedAgain()
    {
        Repository.CommitOnMain("feat(c): something new", "LouisAgent.C/Change.cs");
        Repository.Tag("LouisAgent.C-0.11.0");

        AssertReleases("LouisAgent.C-0.11.0");
    }

    /// <summary>With no release tag at all the last releases are unknown, so the run stops and says why.</summary>
    [Test]
    public void NoTagAtAll_StopsTheRun()
    {
        Repository.CommitOnMain();
        Repository.RemoveTags();

        AssertStops(null, "no LouisAgent.* tag");
    }

    /// <summary>A file a package ships from outside its folder is its source as well.</summary>
    [Test]
    public void AFileShippedFromOutsideItsFolder_ReleasesThePackage()
    {
        Repository.AddPackage("LouisAgent.Web.Testing");
        Repository.Tag("LouisAgent.Web.Testing-0.1.0");
        Repository.CommitOnMain("fix: a recording",
            "src/tests/engine/LouisAgent.SessionStream.Tests/Fixtures/session-stream.sse");

        AssertReleases("LouisAgent.Web.Testing-0.1.1");
    }

    /// <summary>Two packages whose names start alike keep their folders and their tags apart.</summary>
    [TestCase("LouisAgent.C.Evals/Change.cs", "LouisAgent.C.Evals-0.1.1")]
    [TestCase("LouisAgent.C/Change.cs", "LouisAgent.C-0.10.1")]
    public void ANameThatStartsAnother_IsAPackageOfItsOwn(string file, string release)
    {
        Repository.CommitOnMain("fix: a repair", file);

        AssertReleases(release);
    }

    /// <summary>A release is newer than its own pre-release, so the next version counts from the release.</summary>
    [Test]
    public void ARelease_IsNewerThanItsPreRelease()
    {
        Repository.AddPackage("LouisAgent.E");
        Repository.Tag("LouisAgent.E-0.2.0-beta.1");
        Repository.Tag("LouisAgent.E-0.2.0");
        Repository.CommitOnMain("fix(e): a repair", "LouisAgent.E/Change.cs");

        AssertReleases("LouisAgent.E-0.2.1");
    }

    /// <summary>A package whose newest tag is a pre-release is left for a hand tag, and that is said.</summary>
    [Test]
    public void APackageInPreRelease_IsLeftForAHandTag()
    {
        Repository.AddPackage("LouisAgent.E");
        Repository.Tag("LouisAgent.E-0.2.0");
        Repository.Tag("LouisAgent.E-0.3.0-beta.1");
        Repository.CommitOnMain("fix(e): a repair", "LouisAgent.E/Change.cs");

        AssertReleases("", "LouisAgent.E is not released: its newest tag, LouisAgent.E-0.3.0-beta.1, is a pre-release");
    }

    /// <summary>
    /// A version only goes up: a package with a newer tag on a later commit of main is not released from this one, and
    /// neither is a package built on it, which is said with the package that holds it.
    /// </summary>
    [Test]
    public void APackageReleasedFromALaterCommit_HoldsWhatIsBuiltOnIt()
    {
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");
        Repository.CommitOnMain("fix(a): another", "LouisAgent.A/Change.cs");
        Repository.Tag("LouisAgent.A-0.1.1");
        Repository.StepBack();

        AssertReleases("",
            "LouisAgent.A is not released: its newest tag, LouisAgent.A-0.1.1, is not in this commit's history",
            "LouisAgent.B is not released: it is built on LouisAgent.A, whose newest tag, LouisAgent.A-0.1.1, is not",
            "LouisAgent.D is not released: it is built on LouisAgent.A, whose newest tag, LouisAgent.A-0.1.1, is not");
    }

    /// <summary>
    /// A package in pre-release holds what is built on it even when it didn't change itself, since a release should
    /// never depend on a pre-release; what it is built on is released all the same.
    /// </summary>
    [Test]
    public void APackageInPreRelease_HoldsWhatIsBuiltOnIt()
    {
        Repository.Tag("LouisAgent.B-0.2.0-beta.1");
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");

        AssertReleases("LouisAgent.A-0.1.1",
            "LouisAgent.B is not released: its newest tag, LouisAgent.B-0.2.0-beta.1, is a pre-release",
            "LouisAgent.D is not released: it is built on LouisAgent.B, whose newest tag, LouisAgent.B-0.2.0-beta.1");
    }

    /// <summary>
    /// A package released by hand after a change to one it is built on is released again with that one, although
    /// nothing changed since its own tag: the version on the feed points at the older neighbour.
    /// </summary>
    [Test]
    public void APackageTaggedBeforeWhatItIsBuiltOn_IsReleasedWithIt()
    {
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");
        Repository.Tag("LouisAgent.B-0.1.1");
        Repository.CommitOnMain("docs: a guide", "docs/guide.md");

        AssertReleases("LouisAgent.A-0.1.1 LouisAgent.B-0.1.2 LouisAgent.D-0.1.1");
    }

    /// <summary>What is built on a package a person tagged on this commit is released with that tag.</summary>
    [Test]
    public void WhatIsBuiltOnATaggedPackage_IsReleasedWithIt()
    {
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");
        Repository.Tag("LouisAgent.A-0.2.0");

        AssertReleases("LouisAgent.A-0.2.0 LouisAgent.B-0.1.1 LouisAgent.D-0.1.1");
    }

    /// <summary>
    /// A tag on a commit main doesn't hold was refused, so it neither holds its package nor counts as its last release;
    /// only its name is taken, and the next free one is used.
    /// </summary>
    [Test]
    public void ARefusedTag_HoldsNothing_ButItsName()
    {
        Repository.CommitOffMain();
        Repository.Tag("LouisAgent.A-0.1.1");
        Repository.Tag("LouisAgent.E-0.1.0");
        Repository.ReturnToMain();
        Repository.AddPackage("LouisAgent.E");
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");

        AssertReleases("LouisAgent.A-0.1.2 LouisAgent.B-0.1.1 LouisAgent.D-0.1.1 LouisAgent.E-0.1.1");
    }

    /// <summary>
    /// A tag by hand never leaves behind a changed package it is built on, whose version on the feed lacks the change:
    /// the run stops, naming that package.
    /// </summary>
    [Test]
    public void AHandTag_BuiltOnAChangedPackageWithNoTag_StopsTheRun()
    {
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");
        Repository.Tag("LouisAgent.B-0.1.1");

        AssertStops(TagMode, "LouisAgent.B-0.1.1 is built on LouisAgent.A, which changed");
    }

    /// <summary>With the changed package tagged on the commit too, the two are released together.</summary>
    [Test]
    public void AHandTag_WithTheChangedPackageTaggedToo_IsListed()
    {
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");
        Repository.Tag("LouisAgent.A-0.1.1");
        Repository.Tag("LouisAgent.B-0.1.1");

        var run = Repository.FindReleases(TagMode);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Is.EqualTo("LouisAgent.A-0.1.1 LouisAgent.B-0.1.1\n"));
        });
    }

    /// <summary>
    /// A merge's run holds a tag on its commit to the same rule: a changed package it is built on that the merge may
    /// not release itself stops the run.
    /// </summary>
    [Test]
    public void AHandTagOnAMerge_BuiltOnAChangedPackageLeftAlone_StopsTheRun()
    {
        Repository.Tag("LouisAgent.A-0.2.0-beta.1");
        Repository.CommitOnMain("fix(a): a repair", "LouisAgent.A/Change.cs");
        Repository.Tag("LouisAgent.B-0.1.1");

        AssertStops(null, "LouisAgent.B-0.1.1 is built on LouisAgent.A, which changed");
    }

    /// <summary>A tag of something that is no package stops the run, naming it.</summary>
    [Test]
    public void ATagOfNoPackage_StopsTheRun()
    {
        Repository.Tag("LouisAgent.Nowhere-1.0.0");

        AssertStops(TagMode, "LouisAgent.Nowhere-1.0.0 names no package");
    }

    /// <summary>
    /// The check reads the remote's main and nothing else that goes by the same short name, such as a tag called
    /// origin/main on the very commit it would let through.
    /// </summary>
    [TestCase(TagMode)]
    [TestCase(null)]
    public void ATagNamedAsMain_DoesNotStandInForIt(string? mode)
    {
        Repository.CommitOffMain();
        Repository.Tag("LouisAgent.C-0.11.0");
        Repository.Tag("origin/main");

        AssertStops(mode, "origin/main does not hold");
    }

    /// <summary>
    /// Runs the finder as a merge does and holds it to exactly these releases, on one line, and to each reason it gives
    /// for one it leaves out.
    /// </summary>
    private void AssertReleases(string releases, params string[] reasons)
    {
        var run = Repository.FindReleases(null);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Is.EqualTo(releases.Length == 0 ? "" : $"{releases}\n"));
            foreach (string reason in reasons) Assert.That(run.Error, Does.Contain(reason));
        });
    }

    /// <summary>Runs the finder in this mode and holds it to list nothing, to fail, and to say this.</summary>
    private void AssertStops(string? mode, string reason)
    {
        var run = Repository.FindReleases(mode);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Is.Empty);
            Assert.That(run.Error, Does.Contain(reason));
        });
    }
}
