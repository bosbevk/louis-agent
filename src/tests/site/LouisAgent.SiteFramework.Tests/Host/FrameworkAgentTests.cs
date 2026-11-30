using LouisAgent.Agents.Framework;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Framework;
using LouisAgent.Packs.Docs;

namespace LouisAgent.SiteFramework.Tests.Host;

/// <summary>
/// The framework's host runs the framework Orbi and nothing else: one line adds its identity on exactly the two packs
/// it names, the docs and the site, so a visitor reaches no shell, no files and no leads.
/// </summary>
public class FrameworkAgentTests
{
    /// <summary>
    /// The framework Orbi's Add method asks for exactly the packs its identity names, and the docs pack is the
    /// host's instance, built with the host's settings.
    /// </summary>
    [Test]
    public void TheFrameworkOrbi_AsksForExactlyThePacksItsIdentityNames()
    {
        var docs = new DocsPack(new DocsOptions { Root = "test-docs" });
        var catalog = new LouisAgentBuilder().AddPack(docs).AddFrameworkOrbi().BuildCatalog();
        var orbi = new FrameworkIdentity();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities.Select(identity => identity.Name), Is.EqualTo(new[] { orbi.Name }));
            Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EquivalentTo(orbi.Packs),
                "every pack it names, no more");
            Assert.That(catalog.Packs.OfType<DocsPack>().Single(), Is.SameAs(docs));
        });
    }

    /// <summary>A host that adds the framework Orbi without the docs pack's instance stops at start-up.</summary>
    [Test]
    public void WithoutTheDocsInstance_StartUpStops() =>
        Assert.Throws<AgentCatalogException>(() => new LouisAgentBuilder().AddFrameworkOrbi().BuildCatalog());

    /// <summary>
    /// The framework site's program gives the docs pack's instance and adds the framework Orbi with one line, and
    /// writes no catalogue of its own.
    /// </summary>
    [Test]
    public void TheProgram_AddsTheFrameworkOrbi_AndWritesNoCatalogue()
    {
        string program = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/site/LouisAgent.SiteFrameworkApi/Program.cs"));

        Assert.Multiple(() =>
        {
            Assert.That(program, Does.Contain(".AddFrameworkOrbi()"));
            Assert.That(program, Does.Contain("new DocsPack("));
            Assert.That(program, Does.Not.Contain("AddCatalog("));
            Assert.That(program, Does.Not.Contain("AgentCatalog.CoreOnly"));
        });
    }
}
