using LouisAgent.Site.IntegrationTests.Deploy.Registry;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Site.IntegrationTests.Deploy;

/// <summary>
/// What deploy.ps1 images does with a manifest that has no tag and is no part of what stays: it may be all that shows
/// of a version the lists leave out, so only one older than the tenth newest goes.
/// </summary>
[TestFixture("louis-agent-app", "louis-agent-site")]
[TestFixture("louis-agent-framework-app", "louis-agent-site-framework")]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[Parallelizable(ParallelScope.All)]
[Category("Integration")]
public class ImagesUntaggedTests(string app, string repository)
{
    /// <summary>This test's made-up registry, empty at first.</summary>
    private readonly WebsiteImages _images = new(app, repository);

    /// <summary>This test's copy of the two files, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh copy of the script and its functions.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create(ImagesVerbTests.Script, ImagesVerbTests.Functions);

    /// <summary>Removes the copy.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// A newer version that both lists leave out has only its parts left to show, so they stay, and the list says why.
    /// </summary>
    [Test]
    public void ANewerVersionMissingFromBothLists_KeepsItsParts()
    {
        var versions = PushFourteen();
        var hidden = _images.Push("hidden", TimeSpan.FromHours(30));
        _images.Delete(hidden.Index);

        var listing = List();

        Assert.Multiple(() =>
        {
            Assert.That(listing.GoingDigests, Is.EquivalentTo(versions[11..].SelectMany(old => old.Digests)));
            Assert.That(listing.Stays.Where(line => line.Contains("may be a hidden version's"))
                .Select(line => line.Split(' ')[^1]), Is.EquivalentTo(hidden.Parts));
        });
    }

    /// <summary>A deletion that was cut off leaves parts older than the ten, which go the next time.</summary>
    [Test]
    public void TheOldPartsOfACutOffDeletion_Go()
    {
        var versions = PushFourteen();
        _images.Delete(versions[13].Index);

        var listing = List();

        Assert.That(listing.GoingDigests,
            Is.EquivalentTo(versions[11..13].SelectMany(old => old.Digests).Concat(versions[13].Parts)));
    }

    /// <summary>With fewer than ten besides the one online there is no tenth to be older than, so none goes.</summary>
    [TestCase(ImagesVerbTests.KeptBesides, false)]
    [TestCase(ImagesVerbTests.KeptBesides + 1, true)]
    public void AnOldPartWithNoTag_GoesOnlyWhereTenStandBesides(int count, bool goes)
    {
        var versions = _images.PushDaily(count);
        _images.PutOnline(versions[0]);
        string leftover = StoredVersion.DigestOf("leftover");
        _images.PushUntagged(leftover, TimeSpan.FromDays(30));

        var listing = List();

        Assert.Multiple(() =>
        {
            Assert.That(listing.GoingDigests, goes ? Is.EqualTo(new[] { leftover }) : Is.Empty);
            Assert.That(listing.StayingDigests, goes ? Has.None.EqualTo(leftover) : Has.One.EqualTo(leftover));
        });
    }

    /// <summary>The ten are counted besides the one online, so an old version online doesn't move the tenth.</summary>
    [Test]
    public void TheVersionOnline_IsNotCountedAmongTheTen()
    {
        var versions = _images.PushDaily(14);
        _images.PutOnline(versions[13]);
        string newer = StoredVersion.DigestOf("newer");
        string older = StoredVersion.DigestOf("older");
        _images.PushUntagged(newer, TimeSpan.FromDays(9.5));
        _images.PushUntagged(older, TimeSpan.FromDays(12));

        var listing = List();

        Assert.Multiple(() =>
        {
            Assert.That(listing.StayingDigests, Has.One.EqualTo(newer));
            Assert.That(listing.GoingDigests, Has.One.EqualTo(older));
        });
    }

    /// <summary>A part with no tag goes only when it is older than the tenth newest, and one as old stays.</summary>
    [TestCase(0, false)]
    [TestCase(1, true)]
    public void APartAsOldAsTheTenth_Stays(int secondsOlder, bool goes)
    {
        PushFourteen();
        string part = StoredVersion.DigestOf("part");
        // The tenth besides the one online is the version eleven days old.
        _images.PushUntagged(part, TimeSpan.FromDays(11) + TimeSpan.FromSeconds(secondsOlder));

        var listing = List();

        Assert.Multiple(() =>
        {
            Assert.That(listing.GoingDigests.Contains(part), Is.EqualTo(goes));
            Assert.That(listing.StayingDigests.Contains(part), Is.EqualTo(!goes));
        });
    }

    /// <summary>A part's age is that of the newest of its times, so either one newer than the tenth keeps it.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void APartWithEitherTimeNewerThanTheTenth_Stays(bool whenMade)
    {
        PushFourteen();
        string part = StoredVersion.DigestOf("part");
        _images.PushUntagged(part, TimeSpan.FromDays(30));
        var newer = _images.Before(TimeSpan.FromDays(2));
        int at = _images.Manifests.FindIndex(entry => entry.Digest == part);
        var entry = _images.Manifests[at];
        _images.Manifests[at] = whenMade ? entry with { CreatedTime = newer } : entry with { LastUpdateTime = newer };

        var listing = List();

        Assert.That(listing.StayingDigests, Has.One.EqualTo(part));
    }

    /// <summary>Fourteen versions a day apart, the newest online, so the tenth besides it is eleven days old.</summary>
    private StoredVersion[] PushFourteen()
    {
        var versions = _images.PushDaily(14);
        _images.PutOnline(versions[0]);
        return versions;
    }

    /// <summary>Runs the verb for this website on what the registry holds now, and reads what it listed.</summary>
    private ImageListing List()
    {
        _clone.FakeAz(_images.ToStandIn());
        var run = _clone.RunScript(ImagesVerbTests.Script, "images", "-App", app);
        Assert.That(run.ExitCode, Is.Zero, run.Error);
        return ImageListing.From(run);
    }
}
