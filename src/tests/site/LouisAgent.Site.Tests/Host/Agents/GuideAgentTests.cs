using LouisAgent.Agents.Guide;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Guide;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.Leads;

namespace LouisAgent.Site.Tests.Host.Agents;

/// <summary>The guide is one package a host adds with one line, on exactly the packs its identity names.</summary>
public class GuideAgentTests
{
    /// <summary>
    /// The guide's Add method asks for exactly the packs its identity names, and the docs and the leads packs are the
    /// host's instances, built with the host's settings.
    /// </summary>
    [Test]
    public void TheGuide_AsksForExactlyThePacksItsIdentityNames()
    {
        var docs = new DocsPack(new DocsOptions { Root = "test-docs" });
        var leads = new LeadsPack(new LeadsOptions { To = "a@example.test" });
        var catalog = new LouisAgentBuilder().AddPack(docs).AddPack(leads).AddGuide().BuildCatalog();
        var guide = new GuideIdentity();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities.Select(identity => identity.Name), Is.EqualTo(new[] { guide.Name }));
            Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EquivalentTo(guide.Packs),
                "every pack it names, no more");
            Assert.That(catalog.Packs.OfType<DocsPack>().Single(), Is.SameAs(docs));
            Assert.That(catalog.Packs.OfType<LeadsPack>().Single(), Is.SameAs(leads));
        });
    }

    /// <summary>A host that adds the guide without the leads pack's instance stops at start-up.</summary>
    [Test]
    public void WithoutTheLeadsInstance_StartUpStops() =>
        Assert.Throws<AgentCatalogException>(() => new LouisAgentBuilder()
            .AddPack(new DocsPack(new DocsOptions { Root = "test-docs" })).AddGuide().BuildCatalog());
}
