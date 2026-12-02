using LouisAgent.Abstractions.Packs;
using LouisAgent.Agents.Showroom;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Showroom;
using LouisAgent.Packs.Leads;

namespace LouisAgent.Site.Tests.Host.Agents;

/// <summary>
/// Each of the showroom's businesses is one line a host adds: only its own identity from the shared library, on the
/// packs it names, and the three together hold those packs once.
/// </summary>
public class ShowroomAgentsTests
{
    /// <summary>Each business's Add method, with the identity it must bring.</summary>
    private static IEnumerable<TestCaseData> Businesses()
    {
        yield return new TestCaseData(
                (Func<LouisAgentBuilder, LouisAgentBuilder>)(agent => agent.AddWheatfieldKitchen()),
                new RestaurantIdentity())
            .SetName("Wheatfield Kitchen");
        yield return new TestCaseData(
                (Func<LouisAgentBuilder, LouisAgentBuilder>)(agent => agent.AddKoringlandAttorneys()),
                new LawPracticeIdentity())
            .SetName("Koringland Attorneys");
        yield return new TestCaseData(
                (Func<LouisAgentBuilder, LouisAgentBuilder>)(agent => agent.AddSeemeeuGuesthouse()),
                new GuesthouseIdentity())
            .SetName("Seemeeu Guesthouse");
    }

    /// <summary>
    /// A business's Add method brings only its own identity and asks for exactly the packs it names, the leads pack
    /// the host's instance.
    /// </summary>
    [TestCaseSource(nameof(Businesses))]
    public void EachBusiness_AddsOnlyItsOwnIdentity_OnThePacksItNames(
        Func<LouisAgentBuilder, LouisAgentBuilder> add, IAgentIdentity business)
    {
        var leads = new LeadsPack(new LeadsOptions { To = "a@example.test" });
        var catalog = add(new LouisAgentBuilder().AddPack(leads)).BuildCatalog();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities.Select(identity => identity.Name), Is.EqualTo(new[] { business.Name }));
            Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EquivalentTo(business.Packs),
                "every pack it names, no more");
            Assert.That(catalog.Packs.OfType<LeadsPack>().Single(), Is.SameAs(leads));
        });
    }

    /// <summary>The three businesses together hold the packs they share once.</summary>
    [Test]
    public void TheThreeTogether_HoldTheirSharedPacksOnce()
    {
        var catalog = new LouisAgentBuilder().AddPack(new LeadsPack(new LeadsOptions { To = "a@example.test" }))
            .AddWheatfieldKitchen().AddKoringlandAttorneys().AddSeemeeuGuesthouse().BuildCatalog();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities, Has.Count.EqualTo(3));
            Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EquivalentTo(new RestaurantIdentity().Packs));
        });
    }
}
