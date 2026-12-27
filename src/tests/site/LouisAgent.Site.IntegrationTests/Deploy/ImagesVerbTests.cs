using LouisAgent.Site.IntegrationTests.Deploy.Registry;
using LouisAgent.Testing.Secrets;
using LouisAgent.Testing.Secrets.StandIns;

namespace LouisAgent.Site.IntegrationTests.Deploy;

/// <summary>
/// deploy.ps1 images lists, for one website, which images stay in the registry and which would go. The real script
/// runs, and a stand-in az answers it, so nothing here reaches Azure.
/// </summary>
[TestFixture("louis-agent-app", "louis-agent-site")]
[TestFixture("louis-agent-framework-app", "louis-agent-site-framework")]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[Parallelizable(ParallelScope.All)]
[Category("Integration")]
public class ImagesVerbTests(string app, string repository)
{
    private const string Script = "src/site/deploy/azure/deploy.ps1";

    /// <summary>The file beside it that holds the verb's functions, which it loads.</summary>
    private const string Functions = "src/site/deploy/azure/images.ps1";

    /// <summary>The heading over what stays.</summary>
    private const string StaysHeading = "Stays";

    /// <summary>The heading over what would go.</summary>
    private const string GoesHeading = "Would go";

    /// <summary>How many versions stay besides the one online.</summary>
    private const int KeptBesides = 10;

    /// <summary>An age just inside the hour that keeps everything, with room for a slow run.</summary>
    private static readonly TimeSpan JustUnderAnHour = TimeSpan.FromMinutes(55);

    /// <summary>An age just past it.</summary>
    private static readonly TimeSpan JustOverAnHour = TimeSpan.FromMinutes(61);

    /// <summary>This test's made-up registry, empty at first.</summary>
    private readonly WebsiteImages _images = new(app, repository);

    /// <summary>This test's copy of the two files, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh copy of the script and its functions.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create(Script, Functions);

    /// <summary>Removes the copy.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// The version online and the ten newest besides it stay, each with its parts. The rest is listed by digest, the
    /// versions before their parts, and all the script did was ask.
    /// </summary>
    [Test]
    public void TheVersionOnlineAndTheTenNewestBesides_Stay()
    {
        var versions = _images.PushDaily(14);
        _images.PutOnline(versions[0]);

        var run = List(_images.ToStandIn());

        var stay = versions[..(KeptBesides + 1)];
        AssertListed(run, stay, versions[(KeptBesides + 1)..]);
        Assert.Multiple(() =>
        {
            Assert.That(Digests(run, GoesHeading).Take(3), Is.EqualTo(versions[11..].Select(old => old.Index)),
                "the versions come before the parts");
            Assert.That(LinesUnder(run, StaysHeading).Where(line => line.Contains("online")),
                Is.EqualTo(new[] { LineOf(run, versions[0]) }), "the one online is marked, and no other");
            string[] lists =
            [
                _images.Ask(AzQuestion.Online, versions[0]), _images.Ask(AzQuestion.Tags, versions[0]),
                _images.Ask(AzQuestion.Manifests, versions[0])
            ];
            Assert.That(_clone.AzQuestions.Take(lists.Length), Is.EqualTo(lists), "the tags before the manifests");
            Assert.That(_clone.AzQuestions.Skip(lists.Length),
                Is.EquivalentTo(stay.Select(kept => _images.Ask(AzQuestion.Parts, kept))), "it opens what stays");
        });
    }

    /// <summary>A version online that is far older than the ten stays, and costs none of them its place.</summary>
    [Test]
    public void AnOldVersionOnline_Stays_BesidesTheTen()
    {
        var versions = _images.PushDaily(14);
        _images.PutOnline(versions[13]);

        var run = List(_images.ToStandIn());

        AssertListed(run, [.. versions[..KeptBesides], versions[13]], versions[KeptBesides..13]);
        Assert.That(LineOf(run, versions[13]), Does.Contain("online"));
    }

    /// <summary>While a release goes out two versions are online: both stay, with ten besides them.</summary>
    [Test]
    public void TwoVersionsOnline_BothStay_BesidesTheTen()
    {
        var versions = _images.PushDaily(14);
        _images.PutOnline(versions[13]);
        _images.PutOnline(versions[0]);

        var run = List(_images.ToStandIn());

        AssertListed(run, [.. versions[..(KeptBesides + 1)], versions[13]], versions[(KeptBesides + 1)..13]);
        Assert.Multiple(() =>
        {
            Assert.That(LineOf(run, versions[0]), Does.Contain("online"));
            Assert.That(LineOf(run, versions[13]), Does.Contain("online"));
        });
    }

    /// <summary>Which version is newer is the registry's to say: a tag's name is only the builder's clock.</summary>
    [Test]
    public void TheNewest_GoByTheRegistrysTime_NotByName()
    {
        // The newest has the lowest name, so by name the wrong three would go.
        var versions = Enumerable.Range(1, 14)
            .Select(days => _images.Push($"2026-11-{days:00}-1200", TimeSpan.FromDays(days))).ToArray();
        _images.PutOnline(versions[0]);

        var run = List(_images.ToStandIn());

        AssertListed(run, versions[..(KeptBesides + 1)], versions[(KeptBesides + 1)..]);
    }

    /// <summary>
    /// A version stays while any of its times is under an hour old, on its tag or on its manifest, though it is none
    /// of the ten newest.
    /// </summary>
    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void AnyTimeUnderAnHourOld_KeepsAVersion(bool onTheTag, bool whenMade)
    {
        var versions = PushInTheLastMinutes(KeptBesides + 1);
        var old = _images.Push("old", TimeSpan.FromDays(5));
        var recent = _images.Before(JustUnderAnHour);
        WebsiteImages.Change(onTheTag ? _images.Tags : _images.Manifests, old,
            entry => whenMade ? entry with { CreatedTime = recent } : entry with { LastUpdateTime = recent });

        var run = List(_images.ToStandIn());

        AssertListed(run, [.. versions, old], []);
    }

    /// <summary>
    /// An image that is being pushed has no tag yet and looks like a leftover, so it stays for its first hour; a
    /// version or a leftover past that hour would go.
    /// </summary>
    [Test]
    public void AfterItsFirstHour_ALeftoverWouldGo()
    {
        var versions = PushInTheLastMinutes(KeptBesides + 1);
        var old = _images.Push("old", JustOverAnHour);
        string arriving = StoredVersion.DigestOf("arriving");
        string leftover = StoredVersion.DigestOf("leftover");
        _images.PushUntagged(arriving, JustUnderAnHour);
        _images.PushUntagged(leftover, JustOverAnHour);

        var run = List(_images.ToStandIn());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Digests(run, StaysHeading),
                Is.EquivalentTo(versions.Select(version => version.Index).Append(arriving)));
            Assert.That(Digests(run, GoesHeading), Is.EquivalentTo(old.Digests.Append(leftover)));
        });
    }

    /// <summary>A part that a kept version points at stays, though a version that would go points at it too.</summary>
    [Test]
    public void APartOfAKeptVersion_Stays_ThoughAnOldOnePointsAtItToo()
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        var (kept, old) = (versions[0], versions[11]);
        _images.Manifests.RemoveAll(entry => entry.Digest == old.Image);
        _images.Open(old.Index, WebsiteImages.IndexKind, WebsiteImages.ImageKind, kept.Image, old.Attestation);

        var run = List(_images.ToStandIn());

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Digests(run, GoesHeading), Is.EqualTo(new[] { old.Index, old.Attestation }));
        });
    }

    /// <summary>
    /// A version somebody locked stays with its parts, whether the lock is on its tag or on its manifest, and whether
    /// it is against deleting or against writing.
    /// </summary>
    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void ALockedVersion_Stays(bool onTheTag, bool againstDeleting)
    {
        var versions = _images.PushDaily(14);
        _images.PutOnline(versions[0]);
        var locked = new RegistryEntry.Attributes(!againstDeleting, againstDeleting);
        WebsiteImages.Change(onTheTag ? _images.Tags : _images.Manifests, versions[13],
            entry => entry with { ChangeableAttributes = locked });

        var run = List(_images.ToStandIn());

        AssertListed(run, [.. versions[..(KeptBesides + 1)], versions[13]], versions[(KeptBesides + 1)..13]);
        Assert.That(LineOf(run, versions[13]), Does.Contain("locked"));
    }

    /// <summary>
    /// A question Azure doesn't answer, or answers with nothing, with something else than JSON, with half of it or
    /// with another shape, stops the run before a line of the list is printed.
    /// </summary>
    [Test]
    public void AnUnclearAnswer_StopsTheRun([Values] AzQuestion question, [Values] UnclearAnswer answer)
    {
        var versions = _images.PushDaily(12);
        // Two are online, so that every answer has an item to stop after.
        _images.PutOnline(versions[0]);
        _images.PutOnline(versions[1]);
        var az = _images.ToStandIn();
        MakeUnclear(az, _images.Ask(question, versions[0]), answer, question == AzQuestion.Parts);

        var run = List(az);

        AssertStopped(run, answer switch
        {
            UnclearAnswer.Fails => "failed (1)",
            UnclearAnswer.SaysNothing => "answered nothing",
            _ => "can't be read"
        });
    }

    /// <summary>A line of either list that lacks what the choice rests on stops the run.</summary>
    [TestCaseSource(nameof(IncompleteLines))]
    public void ALineThatLacksAPart_StopsTheRun(bool aTag, Func<RegistryEntry, RegistryEntry> withoutIt)
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        WebsiteImages.Change(aTag ? _images.Tags : _images.Manifests, versions[11], withoutIt);

        AssertStopped(List(_images.ToStandIn()), "is incomplete");
    }

    /// <summary>Azure naming no version online stops the run, since every website has one.</summary>
    [Test]
    public void NoVersionOnline_StopsTheRun()
    {
        _images.PushDaily(12);

        AssertStopped(List(_images.ToStandIn()), "no version");
    }

    /// <summary>
    /// A version online that isn't an image of this website's own repository stops the run: another product's,
    /// another registry's, one whose name only starts the same, or one named by its digest. The website's own beside
    /// it changes nothing.
    /// </summary>
    [TestCase("acrpulsza.azurecr.io/another-product:1.0")]
    [TestCase("elsewhere.azurecr.io/{0}:1.0")]
    [TestCase("acrpulsza.azurecr.io/{0}-next:1.0")]
    [TestCase("acrpulsza.azurecr.io/{0}@sha256:1.0")]
    [TestCase("")]
    public void AnotherRepositorysImageOnline_StopsTheRun(string image)
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        _images.Online.Add(string.Format(image, repository));

        AssertStopped(List(_images.ToStandIn()), $"isn't one of {repository}");
    }

    /// <summary>A version online that the list of tags leaves out means the list was cut short.</summary>
    [Test]
    public void AnOnlineVersionThatHasNoTag_StopsTheRun()
    {
        _images.PushDaily(12);
        _images.PutOnline(new StoredVersion("gone"));

        AssertStopped(List(_images.ToStandIn()), "isn't among the tags");
    }

    /// <summary>A tag whose manifest isn't listed means the list of manifests was cut short.</summary>
    [Test]
    public void ATagWithNoManifest_StopsTheRun()
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        _images.Manifests.RemoveAll(entry => entry.Digest == versions[11].Index);

        AssertStopped(List(_images.ToStandIn()), "no manifest");
    }

    /// <summary>A manifest whose tag isn't listed means the list of tags was cut short.</summary>
    [Test]
    public void AManifestWhoseTagIsMissing_StopsTheRun()
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        _images.Tags.RemoveAll(entry => entry.Name == versions[11].Tag);

        AssertStopped(List(_images.ToStandIn()), "isn't among the tags");
    }

    /// <summary>A version pushed between the two questions shows only among the manifests, and stays.</summary>
    [Test]
    public void AVersionPushedBetweenTheQuestions_Stays()
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        var arrived = _images.Push("arrived", TimeSpan.FromSeconds(5));
        _images.Tags.RemoveAll(entry => entry.Name == arrived.Tag);

        AssertListed(List(_images.ToStandIn()), [arrived, .. versions[..(KeptBesides + 1)]], versions[11..]);
    }

    /// <summary>A kept version whose part isn't listed means the list of manifests was cut short.</summary>
    [Test]
    public void AKeptVersionWithAMissingPart_StopsTheRun()
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        _images.Manifests.RemoveAll(entry => entry.Digest == versions[5].Attestation);

        AssertStopped(List(_images.ToStandIn()), "isn't among the manifests");
    }

    /// <summary>
    /// A kept manifest of a kind the script doesn't know, an index that points at another index and an index that
    /// points at nothing each stop the run, since their parts can't be told.
    /// </summary>
    [TestCase("application/vnd.oci.artifact.manifest.v1+json", WebsiteImages.ImageKind, 2, "doesn't know")]
    [TestCase(WebsiteImages.IndexKind, WebsiteImages.IndexKind, 2, "doesn't know")]
    [TestCase(WebsiteImages.IndexKind, WebsiteImages.ImageKind, 0, "names no parts")]
    public void AKeptManifestItCantFollow_StopsTheRun(string kind, string partKind, int parts, string reason)
    {
        var versions = _images.PushDaily(12);
        _images.PutOnline(versions[0]);
        _images.Open(versions[5].Index, kind, partKind, versions[5].Parts[..parts]);

        AssertStopped(List(_images.ToStandIn()), reason);
    }

    /// <summary>The file of functions does nothing by itself: run on its own, it asks nothing and says nothing.</summary>
    [Test]
    public void TheFunctionsRunAlone_DoNothing()
    {
        _clone.FakeAz(_images.ToStandIn());

        var run = _clone.RunScript(Functions);

        Assert.Multiple(() =>
        {
            Assert.That(run, Is.EqualTo(new ScriptRun(0, "", "")));
            Assert.That(_clone.AzQuestions, Is.Empty);
        });
    }

    /// <summary>Each part of a line that can be missing or cut short, for a tag and for a manifest.</summary>
    private static IEnumerable<TestCaseData> IncompleteLines()
    {
        var lines = new Dictionary<string, Func<RegistryEntry, RegistryEntry>>
        {
            ["no digest"] = entry => entry with { Digest = null },
            ["half a digest"] = entry => entry with { Digest = entry.Digest![..40] },
            ["no time it was made"] = entry => entry with { CreatedTime = null },
            ["no time it changed"] = entry => entry with { LastUpdateTime = null },
            ["no word on a lock"] = entry => entry with { ChangeableAttributes = null }
        };
        foreach (var (what, withoutIt) in lines)
        {
            yield return new TestCaseData(true, withoutIt).SetArgDisplayNames("a tag", what);
            yield return new TestCaseData(false, withoutIt).SetArgDisplayNames("a manifest", what);
        }
    }

    /// <summary>Stores this many versions a minute apart, the newest first and online.</summary>
    private StoredVersion[] PushInTheLastMinutes(int count)
    {
        var versions = Enumerable.Range(1, count)
            .Select(minutes => _images.Push($"minute-{minutes}", TimeSpan.FromMinutes(minutes))).ToArray();
        _images.PutOnline(versions[0]);
        return versions;
    }

    /// <summary>Spoils the answer to one question; <paramref name="oneThing"/> says it isn't a list.</summary>
    private static void MakeUnclear(StandInAz az, string question, UnclearAnswer answer, bool oneThing)
    {
        string right = az.AnswerTo(question);
        string text = answer switch
        {
            UnclearAnswer.Fails => right,
            UnclearAnswer.SaysNothing => "",
            UnclearAnswer.IsNotJson => "Please run az login.",
            UnclearAnswer.IsCutShort => right[..(right.LastIndexOf("},", StringComparison.Ordinal) + 1)],
            UnclearAnswer.HasAnotherShape => oneThing ? $"[{right}]" : "{\"value\":[]}",
            _ => throw new ArgumentOutOfRangeException(nameof(answer), answer, null)
        };
        az.Give(question, text, answer == UnclearAnswer.Fails ? 1 : 0);
    }

    /// <summary>Runs the verb for this website, with this stand-in answering.</summary>
    private ScriptRun List(StandInAz az)
    {
        _clone.FakeAz(az);
        return _clone.RunScript(Script, "images", "-App", app);
    }

    /// <summary>The run listed these versions as staying, and every manifest of those others as going.</summary>
    private static void AssertListed(ScriptRun run, StoredVersion[] stay, StoredVersion[] go) =>
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Digests(run, StaysHeading), Is.EquivalentTo(stay.Select(version => version.Index)), "stays");
            Assert.That(Digests(run, GoesHeading), Is.EquivalentTo(go.SelectMany(version => version.Digests)), "goes");
            Assert.That(run.Output, Does.Contain($"and the {stay.Length * 2} parts"), "the parts that stay");
        });

    /// <summary>The run ended with an error that gives this reason, and printed no list at all.</summary>
    private static void AssertStopped(ScriptRun run, string reason) =>
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Output, Is.Empty);
            // pwsh draws a bar before each line of an error it wraps.
            Assert.That(run.Said.Replace(" | ", " "), Does.Contain(reason));
        });

    /// <summary>The indented lines under a heading.</summary>
    private static string[] LinesUnder(ScriptRun run, string heading) =>
    [
        .. run.Output.Split('\n').SkipWhile(line => !line.StartsWith(heading, StringComparison.Ordinal)).Skip(1)
            .TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal)).Select(line => line.Trim())
    ];

    /// <summary>The digests under a heading, each the last word of its line.</summary>
    private static string[] Digests(ScriptRun run, string heading) =>
        [.. LinesUnder(run, heading).Select(line => line.Split(' ')[^1])];

    /// <summary>The line of a version that stays.</summary>
    private static string LineOf(ScriptRun run, StoredVersion version) =>
        LinesUnder(run, StaysHeading).Single(line => line.EndsWith(version.Index, StringComparison.Ordinal));
}
