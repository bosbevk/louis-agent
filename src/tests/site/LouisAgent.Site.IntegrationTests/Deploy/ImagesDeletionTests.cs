using LouisAgent.Site.IntegrationTests.Deploy.Registry;
using LouisAgent.Testing.Secrets;
using LouisAgent.Testing.Secrets.StandIns;

namespace LouisAgent.Site.IntegrationTests.Deploy;

/// <summary>
/// deploy.ps1 images -Delete deletes, for one website, the images it listed and no other, and nothing at all when
/// anything is unclear. The real script runs, and a stand-in az takes its commands, so nothing here reaches Azure.
/// </summary>
[TestFixture("louis-agent-app", "louis-agent-site")]
[TestFixture("louis-agent-framework-app", "louis-agent-site-framework")]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[Parallelizable(ParallelScope.All)]
[Category("Integration")]
public class ImagesDeletionTests(string app, string repository)
{
    /// <summary>The line of images.ps1 that hands on what to delete, which a test gives something else.</summary>
    private const string HandsOn = "Remove-Manifest $AppInfo.Image $row.Digest";

    /// <summary>This test's made-up registry, empty at first.</summary>
    private readonly WebsiteImages _images = new(app, repository);

    /// <summary>This test's copy of the two files, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>Everything the script told az to delete, each command as it was given.</summary>
    private string[] Deletions => [.. _clone.AzQuestions.Where(asked => asked.Contains(" delete "))];

    /// <summary>A fresh copy of the script and its functions.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create(ImagesVerbTests.Script, ImagesVerbTests.Functions);

    /// <summary>Removes the copy.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// Exactly what is on the printed list goes, one digest at a time and the versions before their parts, after a
    /// whole second look. Nobody is asked for a yes, and the run says what it deleted.
    /// </summary>
    [Test]
    public void WhatWasListed_Goes_TheVersionsFirst()
    {
        var versions = PushFourteen();

        var run = Delete(_images.ToStandIn());

        var listing = ImageListing.From(run);
        var gone = versions[11..];
        // One look asks for the three lists, then opens the eleven versions that stay.
        const int asksInALook = 14;
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Deletions, Is.EqualTo(listing.GoingDigests.Select(_images.DeletionOf)), "the printed list");
            Assert.That(Deletions, Is.EquivalentTo(gone.SelectMany(old => old.Digests).Select(_images.DeletionOf)));
            Assert.That(Deletions.Take(3), Is.EqualTo(gone.Select(old => _images.DeletionOf(old.Index))), "versions");
            Assert.That(_clone.AzQuestions.Skip(asksInALook * 2), Is.EqualTo(Deletions), "two whole looks come first");
            Assert.That(listing.Deleted, Is.EqualTo(listing.GoingDigests), "the record");
            Assert.That(run.Output, Does.Contain("Deleted 9 of 9"));
        });
    }

    /// <summary>
    /// A release between the two looks doesn't stop the run: what was listed still goes, while the version it pushed
    /// out of the ten and a leftover the first look never saw both wait for the next run.
    /// </summary>
    [Test]
    public void WhatTheSecondLookAdds_IsLeftAlone()
    {
        var versions = PushFourteen();
        var az = _images.ToStandIn();
        _images.PutOnline(_images.Push("released", TimeSpan.FromMinutes(2)));
        // Older than the ten, so the second look would list it.
        _images.PushUntagged(StoredVersion.DigestOf("leftover"), TimeSpan.FromDays(30));
        _images.AnswerNext(az);

        var run = Delete(az);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Deletions, Is.EqualTo(ImageListing.From(run).GoingDigests.Select(_images.DeletionOf)));
            Assert.That(Deletions,
                Is.EquivalentTo(versions[11..].SelectMany(old => old.Digests).Select(_images.DeletionOf)));
        });
    }

    /// <summary>Plain images, and images -Delete -WhatIf, delete nothing, and the second says so.</summary>
    [TestCase("")]
    [TestCase("-Delete -WhatIf", "What if:", "Nothing was deleted")]
    public void WithoutTheSwitchOrWithWhatIf_NothingGoes(string switches, params string[] said)
    {
        PushFourteen();

        var run = Run(_images.ToStandIn(), switches.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(ImageListing.From(run).Goes, Has.Length.EqualTo(9), "the list is printed");
            Assert.That(_clone.AzQuestions, Is.Not.Empty, "the stand-in wrote down what it was asked");
            Assert.That(Deletions, Is.Empty);
            Assert.That(ImageListing.From(run).Deleted, Is.Empty);
            foreach (string words in said) Assert.That(run.Output, Does.Contain(words));
        });
    }

    /// <summary>With nothing on the list the run deletes nothing, says so and ends well.</summary>
    [Test]
    public void AnEmptyList_DeletesNothing_AndEndsWell()
    {
        var versions = _images.PushDaily(5);
        _images.PutOnline(versions[0]);

        var run = Delete(_images.ToStandIn());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain("Nothing to delete"));
            Assert.That(Deletions, Is.Empty);
        });
    }

    /// <summary>
    /// Something on the list that should stay by the second look, or is gone by then, stops the run before the first
    /// deletion, and the error names it.
    /// </summary>
    [TestCaseSource(nameof(ChangesSinceTheList))]
    public void AListedImageThatChangedSince_StopsTheRun(
        Action<WebsiteImages, StoredVersion> change, Func<StoredVersion, string> named, string reason)
    {
        var listed = PushFourteen()[12];
        var az = _images.ToStandIn();
        change(_images, listed);
        _images.AnswerNext(az);

        var run = Delete(az);

        AssertNothingDeleted(run, reason);
        Assert.That(run.Said, Does.Contain(named(listed)));
    }

    /// <summary>
    /// A question Azure doesn't answer, or answers with no answer, deletes nothing, in the first look and in the
    /// second.
    /// </summary>
    [Test]
    public void AnUnclearAnswer_DeletesNothing(
        [Values] AzQuestion question, [Values] UnclearAnswer answer, [Values] bool atFirst)
    {
        var versions = PushFourteen();
        _images.PutOnline(versions[1]);
        var az = _images.ToStandIn();
        _images.Spoil(az, question, versions[0], answer, atFirst);

        AssertNothingDeleted(Delete(az), answer switch
        {
            UnclearAnswer.Fails => "failed (1)",
            UnclearAnswer.SaysNothing => "answered nothing",
            _ => "can't be read"
        });
    }

    /// <summary>Answers that don't fit each other delete nothing, in the first look and in the second.</summary>
    [Test]
    public void AnswersThatDontFit_DeleteNothing(
        [ValueSource(nameof(AnswersThatDontFit))] Misfit misfit, [Values] bool atFirst)
    {
        var versions = PushFourteen();
        var az = _images.ToStandIn();
        misfit.Change(_images, versions);
        if (atFirst) az = _images.ToStandIn();
        else _images.AnswerNext(az);

        AssertNothingDeleted(Delete(az), misfit.Reason);
    }

    /// <summary>
    /// A deletion that is refused stops the rest: the error names the digest and says how many went before it. The
    /// next run takes what was left.
    /// </summary>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(3)]
    [TestCase(8)]
    public void ARefusedDeletion_StopsTheRest_AndTheNextRunTakesThem(int before)
    {
        var versions = PushFourteen();
        string[] listed = ImageListing.From(Run(_images.ToStandIn())).GoingDigests;
        var az = _images.ToStandIn();
        az.Give(_images.DeletionOf(listed[before]), "", 1);

        var run = Delete(az);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(Deletions, Is.EqualTo(listed[..(before + 1)].Select(_images.DeletionOf)), "none after it");
            Assert.That(ImageListing.From(run).Deleted, Is.EqualTo(listed[..before]), "the record");
            Assert.That(Unwrapped(run), Does.Contain(listed[before]).And.Contain($"{before} of 9 went before it"));
            Assert.That(run.Output, Does.Not.Contain("Deleted 9"));
        });

        foreach (string digest in listed[..before]) _images.Delete(digest);
        var next = Delete(_images.ToStandIn());

        Assert.Multiple(() =>
        {
            Assert.That(next.ExitCode, Is.Zero, next.Error);
            Assert.That(Deletions, Is.EquivalentTo(listed[before..].Select(_images.DeletionOf)));
            Assert.That(ImageListing.From(next).StayingDigests,
                Is.EquivalentTo(versions[..11].Select(version => version.Index)));
        });
    }

    /// <summary>
    /// The one function that deletes checks for itself: in a copy of the script that hands it another product's name,
    /// or a digest that is empty, cut short or not one, az is never told to delete.
    /// </summary>
    [TestCase("'another-product' $row.Digest", "isn't one of the websites' repositories")]
    [TestCase("\"$($AppInfo.Image)-next\" $row.Digest", "isn't one of the websites' repositories")]
    [TestCase("$AppInfo.Image.ToUpperInvariant() $row.Digest", "isn't one of the websites' repositories")]
    [TestCase("'' $row.Digest", "isn't one of the websites' repositories")]
    [TestCase("$AppInfo.Image ''", "isn't a whole digest")]
    [TestCase("$AppInfo.Image $row.Digest.Substring(0, 40)", "isn't a whole digest")]
    [TestCase("$AppInfo.Image $row.Digest.Substring(7)", "isn't a whole digest")]
    [TestCase("$AppInfo.Image \"$($row.Digest)0\"", "isn't a whole digest")]
    [TestCase("$AppInfo.Image \"$($row.Digest)`n\"", "isn't a whole digest")]
    [TestCase("$AppInfo.Image $row.Digest.ToUpperInvariant()", "isn't a whole digest")]
    public void WhatIsHandedOn_IsCheckedJustBeforeItGoes(string instead, string reason)
    {
        PushFourteen();
        string functions = _clone.InClone(ImagesVerbTests.Functions);
        string text = File.ReadAllText(functions);
        Assert.That(text.Split(HandsOn), Has.Length.EqualTo(2), "the line to change stands there once");
        File.WriteAllText(functions, text.Replace(HandsOn, $"Remove-Manifest {instead}"));

        AssertNothingDeleted(Delete(_images.ToStandIn()), reason);
    }

    /// <summary>-Delete belongs to images alone: any other verb stops with an error before it does anything.</summary>
    [TestCase("infra")]
    [TestCase("build")]
    [TestCase("workspace")]
    [TestCase("secrets")]
    [TestCase("update")]
    [TestCase("release")]
    [TestCase("domain")]
    [TestCase("logs")]
    public void AnotherVerb_RefusesTheSwitch(string verb)
    {
        _clone.FakeAz(_images.ToStandIn());

        var run = _clone.RunScript(ImagesVerbTests.Script, verb, "-App", app, "-Delete");

        AssertNothingDeleted(run, $"-Delete goes with images alone, not with {verb}");
        Assert.Multiple(() =>
        {
            Assert.That(run.Output, Is.Empty);
            Assert.That(_clone.AzQuestions, Is.Empty);
            Assert.That(_clone.DockerArgs, Is.Empty);
        });
    }

    /// <summary>What can happen to a listed version between the two looks, whose digest is named, and why.</summary>
    private static IEnumerable<TestCaseData> ChangesSinceTheList()
    {
        yield return Changed("it is online", (images, listed) => images.PutOnline(listed),
            listed => listed.Index, "should stay by now (online)");
        yield return Changed("its tag is locked", (images, listed) => WebsiteImages.Change(images.Tags, listed, Locked),
            listed => listed.Index, "should stay by now (locked)");
        yield return Changed("its manifest is locked",
            (images, listed) => WebsiteImages.Change(images.Manifests, listed, Locked),
            listed => listed.Index, "should stay by now (locked)");
        yield return Changed("a new version is made of its image", ShareTheImage,
            listed => listed.Image, "should stay by now (part of one that stays)");
        yield return Changed("it is gone", (images, listed) => images.Delete(listed.Index),
            listed => listed.Index, "is gone by now");
        yield return Changed("a part of it is gone", (images, listed) => images.Delete(listed.Attestation),
            listed => listed.Attestation, "is gone by now");
    }

    /// <summary>One change since the list, with the digest the error names and the reason it gives.</summary>
    private static TestCaseData Changed(string what, Action<WebsiteImages, StoredVersion> change,
        Func<StoredVersion, string> named, string reason) =>
        new TestCaseData(change, named, reason).SetArgDisplayNames(what);

    /// <summary>The same line with a lock against deleting.</summary>
    private static RegistryEntry Locked(RegistryEntry entry) =>
        entry with { ChangeableAttributes = new RegistryEntry.Attributes(false, true) };

    /// <summary>Releases a version whose image is the listed one's, as a build that changed nothing makes.</summary>
    private static void ShareTheImage(WebsiteImages images, StoredVersion listed)
    {
        var released = images.Push("released", TimeSpan.FromMinutes(2));
        images.Open(released.Index, WebsiteImages.IndexKind, WebsiteImages.ImageKind, listed.Image,
            released.Attestation);
    }

    /// <summary>Each way the three lists can disagree, any of which means that one was cut short.</summary>
    private static IEnumerable<Misfit> AnswersThatDontFit() =>
    [
        new("another product online", "isn't one of",
            (images, _) => images.Online.Add("acrpulsza.azurecr.io/another-product:1.0")),
        new("no version online", "no version", (images, _) => images.Online.Clear()),
        new("the one online has no tag", "isn't among the tags",
            (images, _) => images.PutOnline(new StoredVersion("gone"))),
        new("a tag has no manifest", "no manifest",
            (images, versions) => images.Manifests.RemoveAll(entry => entry.Digest == versions[13].Index)),
        new("a manifest's tag is missing", "isn't among the tags",
            (images, versions) => images.Tags.RemoveAll(entry => entry.Digest == versions[13].Index)),
        new("a kept version's part is missing", "isn't among the manifests",
            (images, versions) => images.Manifests.RemoveAll(entry => entry.Digest == versions[5].Image))
    ];

    /// <summary>Fourteen versions a day apart, the newest online, so the last three and their parts would go.</summary>
    private StoredVersion[] PushFourteen()
    {
        var versions = _images.PushDaily(14);
        _images.PutOnline(versions[0]);
        return versions;
    }

    /// <summary>Runs images -Delete for this website, with this stand-in taking the commands.</summary>
    private ScriptRun Delete(StandInAz az) => Run(az, "-Delete");

    /// <summary>Runs images for this website with these switches.</summary>
    private ScriptRun Run(StandInAz az, params string[] switches)
    {
        _clone.FakeAz(az);
        return _clone.RunScript(ImagesVerbTests.Script, ["images", "-App", app, .. switches]);
    }

    /// <summary>The run ended with an error that gives this reason, and az was never told to delete.</summary>
    private void AssertNothingDeleted(ScriptRun run, string reason) =>
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(Deletions, Is.Empty);
            Assert.That(ImageListing.From(run).Deleted, Is.Empty);
            Assert.That(Unwrapped(run), Does.Contain(reason));
        });

    /// <summary>The error on one line, without the bar pwsh draws before each line of one it wraps.</summary>
    private static string Unwrapped(ScriptRun run) => run.Said.Replace(" | ", " ");

    /// <summary>One way the lists can disagree: what it is called, what the error says, and how it is made.</summary>
    public sealed record Misfit(string Name, string Reason, Action<WebsiteImages, StoredVersion[]> Change)
    {
        /// <summary>The name, for the test's own.</summary>
        public override string ToString() => Name;
    }
}
