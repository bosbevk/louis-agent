using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Config.Models;

/// <summary>
/// The pairs a host offers, one per profile: which is its default, which profile a pair names, which pair a profile
/// has, and how the list reads.
/// </summary>
public class ModelPairsTests
{
    /// <summary>A host with a haiku at low default beside a qwen at off, each profile with its alias.</summary>
    private static ModelPairs Host(string profile = "anthropic") => BoundSettings.Llm(("Profile", profile),
        ("Profiles:anthropic:Alias", "haiku"), ("Profiles:anthropic:Thinking", "low"),
        ("Profiles:ollama:Provider", "ollama"), ("Profiles:ollama:Alias", "qwen")).Pairs();

    /// <summary>The host's default is the pair of the profile it runs.</summary>
    [Test]
    public void TheDefault_IsTheHostsProfilesPair() =>
        Assert.That(Host().Default!.Text, Is.EqualTo("haiku at low"));

    /// <summary>A host with no named profile offers no pair at all, even with profiles listed.</summary>
    [Test]
    public void NoNamedProfile_OffersNoPair_EvenWithProfilesListed()
    {
        var pairs = Host(profile: "");

        Assert.Multiple(() =>
        {
            Assert.That((pairs.Default, pairs.Text), Is.EqualTo(((ModelPair?)null, "none")));
            Assert.That(pairs.TryResolve(new ModelPair("qwen", ThinkingEffort.Off), out _), Is.False);
        });
    }

    /// <summary>A pair the host has names its profile; one it hasn't names none.</summary>
    [Test]
    public void TryResolve_NamesTheProfileOfAPairTheHostHas()
    {
        var pairs = Host();

        Assert.Multiple(() =>
        {
            Assert.That(pairs.TryResolve(new ModelPair("qwen", ThinkingEffort.Off), out string? profile), Is.True);
            Assert.That(profile, Is.EqualTo("ollama"));
            Assert.That(pairs.TryResolve(new ModelPair("qwen", ThinkingEffort.High), out _), Is.False);
        });
    }

    /// <summary>The host offers its own pair, any pair it lists, and no pair at all, but never one it lacks.</summary>
    [Test]
    public void Offers_ItsOwnPair_AListedOne_AndNone_ButNoOther()
    {
        var pairs = Host();

        Assert.Multiple(() =>
        {
            Assert.That(pairs.Offers(null), Is.True, "no pair runs on the host's own");
            Assert.That(pairs.Offers(new ModelPair("haiku", ThinkingEffort.Low)), Is.True);
            Assert.That(pairs.Offers(new ModelPair("qwen", ThinkingEffort.Off)), Is.True);
            Assert.That(pairs.Offers(new ModelPair("qwen", ThinkingEffort.High)), Is.False);
        });
    }

    /// <summary>A pair named in another case resolves on the host whose alias is lower-case.</summary>
    [Test]
    public void APairNamedInAnotherCase_ResolvesOnTheHostsAlias()
    {
        ModelPair.TryParse("Qwen", "OFF", out var pair);

        Assert.That(Host().TryResolve(pair!, out string? profile) ? profile : null, Is.EqualTo("ollama"));
    }

    /// <summary>A profile's pair is the one it was listed with.</summary>
    [Test]
    public void PairOf_AnswersAProfilesPair() =>
        Assert.That(Host().PairOf("ollama").Text, Is.EqualTo("qwen at off"));

    /// <summary>
    /// Every pair the host offers, one for each profile, and none when it names no profile of its own.
    /// </summary>
    [Test]
    public void All_IsEveryPairTheHostOffers() =>
        Assert.Multiple(() =>
        {
            Assert.That(Host().All.Select(pair => pair.Text), Is.EquivalentTo(new[] { "haiku at low", "qwen at off" }));
            Assert.That(Host(profile: "").All, Is.Empty);
        });

    /// <summary>The list reads each pair, the default marked.</summary>
    [Test]
    public void Text_ListsThePairsWithTheDefaultMarked() =>
        Assert.That(Host().Text, Is.EqualTo("haiku at low (default), qwen at off"));

    /// <summary>The host's settings hand over the same pairs.</summary>
    [Test]
    public void TheSettings_AnswerThePairsOfTheirProfiles()
    {
        var llm = BoundSettings.Llm(("Profile", "ollama"), ("Profiles:ollama:Provider", "ollama"),
            ("Profiles:ollama:Alias", "qwen"));

        Assert.That(llm.Pairs().Text, Is.EqualTo("qwen at off (default)"));
    }
}
