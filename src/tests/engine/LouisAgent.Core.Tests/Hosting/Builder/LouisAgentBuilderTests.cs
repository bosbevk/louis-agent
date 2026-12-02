using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// F140.1: the builder's catalogue keeps F140's rules. It comes from one source, a pack is added by its
/// instance or its type, the same type is one pack, the host's instance is the one kept, and what can't be built or
/// is added twice stops start-up by name.
/// </summary>
public class LouisAgentBuilderTests
{
    /// <summary>Two agents that ask for the same pack by its type get one pack, built once.</summary>
    [Test]
    public void ThePackAskedForTwiceByType_IsOnePack()
    {
        var catalog = new LouisAgentBuilder().AddPack<SharedPack>().AddPack<SharedPack>().BuildCatalog();

        Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EqualTo(new[] { "shared" }));
    }

    /// <summary>
    /// A pack the host adds as an instance, with its own settings, is the one kept, whether an agent asked for its
    /// type before or after.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void TheHostsInstance_IsThePackKept(bool askedForFirst)
    {
        var hosts = new SettingsPack("the host's");
        var builder = new LouisAgentBuilder();

        if (askedForFirst)
            builder.AddPack<SettingsPack>().AddPack(hosts);
        else
            builder.AddPack(hosts).AddPack<SettingsPack>();

        Assert.That(builder.BuildCatalog().Packs, Is.EqualTo(new IAgentPack[] { hosts }));
    }

    /// <summary>
    /// Two instances of one pack, each with settings of its own, stop the host: neither is taken quietly.
    /// </summary>
    [Test]
    public void TwoInstancesOfOnePack_StopTheHost_NamingIt()
    {
        var builder = new LouisAgentBuilder();

        var refused = Assert.Throws<AgentCatalogException>(() =>
            builder.AddPack(new SettingsPack("one")).AddPack(new SettingsPack("two")))!;

        Assert.That(refused.Message, Does.Contain(nameof(SettingsPack)));
    }

    /// <summary>
    /// A pack asked for by its type that takes settings, which the host never added, stops start-up and says how the
    /// host adds it.
    /// </summary>
    [Test]
    public void APackWithSettingsTheHostNeverAdded_StopsTheHost_SayingHowToAddIt()
    {
        var builder = new LouisAgentBuilder().AddPack<SettingsPack>();

        var refused = Assert.Throws<AgentCatalogException>(() => builder.BuildCatalog())!;

        Assert.That(refused.Message, Does.Contain($"AddPack(new {nameof(SettingsPack)}("));
    }

    /// <summary>Two pack types that claim one name are refused by the catalogue, as a name twice always is.</summary>
    [Test]
    public void TwoPackTypesWithOneName_AreTheCataloguesRefusal()
    {
        var builder = new LouisAgentBuilder().AddPack<SharedPack>().AddPack<SamePackName>();

        var refused = Assert.Throws<AgentCatalogException>(() => builder.BuildCatalog())!;

        Assert.That(refused.Message, Does.Contain("'shared' is registered twice"));
    }

    /// <summary>
    /// A whole catalogue and parts of one are never mixed: start-up stops and says which it was given.
    /// </summary>
    [Test]
    public void ACatalogueGivenWhole_AndPartByPart_StopsTheHost()
    {
        var builder = new LouisAgentBuilder().AddCatalog(AgentCatalog.CoreOnly).AddPack<SharedPack>();

        var refused = Assert.Throws<AgentCatalogException>(() => builder.BuildCatalog())!;

        Assert.That(refused.Message, Does.Contain("AddCatalog"));
    }

    /// <summary>
    /// The refusal names only the calls the host made beside the whole catalogue, so a host that added an identity
    /// alone isn't told it added a pack.
    /// </summary>
    [Test]
    public void TheTwoSourcesRefusal_NamesOnlyTheCallsMade()
    {
        var builder = new LouisAgentBuilder().AddCatalog(AgentCatalog.CoreOnly).AddIdentity<SoloIdentity>();

        var refused = Assert.Throws<AgentCatalogException>(() => builder.BuildCatalog())!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("AddIdentity"));
            Assert.That(refused.Message, Does.Not.Contain("AddPack"));
        });
    }

    /// <summary>
    /// The catalogue keeps the order parts were first asked for, the host's instance taking its type's place, since
    /// the first identity's voice is the host's default.
    /// </summary>
    [Test]
    public void TheCatalogue_KeepsTheOrderFirstAsked()
    {
        var hostsPack = new SettingsPack("the host's");
        var catalog = new LouisAgentBuilder()
            .AddIdentity<SoloIdentity>().AddIdentity<OtherIdentity>()
            .AddPack<SettingsPack>().AddPack<SharedPack>().AddPack(hostsPack)
            .BuildCatalog();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities.Select(identity => identity.Name), Is.EqualTo(new[] { "solo", "other" }));
            Assert.That(catalog.Packs[0], Is.SameAs(hostsPack), "the host's instance where its type was first asked");
            Assert.That(catalog.Packs[1].Name, Is.EqualTo("shared"));
        });
    }

    /// <summary>
    /// A pack asked for by an abstract type, which nothing can be built from, stops the host by name.
    /// </summary>
    [Test]
    public void APackAskedForByAnAbstractType_StopsTheHost_NamingIt()
    {
        var refused = Assert.Throws<AgentCatalogException>(() => new LouisAgentBuilder().AddPack<AbstractPack>())!;

        Assert.That(refused.Message, Does.Contain($"'{nameof(AbstractPack)}' was asked for by an abstract type"));
    }

    /// <summary>A catalogue given whole is the one the host runs, untouched.</summary>
    [Test]
    public void ACatalogueGivenWhole_IsTheOneBuilt()
    {
        var whole = new AgentCatalog([new SoloIdentity()], [new SharedPack()]);

        Assert.That(new LouisAgentBuilder().AddCatalog(whole).BuildCatalog(), Is.SameAs(whole));
    }

    /// <summary>An identity follows the pack's rules: by its type, once, beside the packs it names.</summary>
    [Test]
    public void AnIdentityAskedForTwice_IsOneIdentity_BesideItsPack()
    {
        var catalog = new LouisAgentBuilder()
            .AddIdentity<SoloIdentity>().AddIdentity<SoloIdentity>().AddPack<SharedPack>()
            .BuildCatalog();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities.Select(identity => identity.Name), Is.EqualTo(new[] { "solo" }));
            Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EqualTo(new[] { "shared" }));
        });
    }

    /// <summary>With nothing added, the host runs core alone.</summary>
    [Test]
    public void NothingAdded_IsCoreAlone()
    {
        var catalog = new LouisAgentBuilder().BuildCatalog();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities, Is.Empty);
            Assert.That(catalog.Packs, Is.Empty);
        });
    }

    /// <summary>A pack with no settings, so its type alone builds it.</summary>
    private sealed class SharedPack : IAgentPack
    {
        public string Name => "shared";
        public IReadOnlyList<PackToolset> Toolsets => [];
        public IFileProvider Prompts { get; } = new NullFileProvider();
        public IReadOnlyList<string> Requires => [];
    }

    /// <summary>Another pack type that claims the shared pack's name.</summary>
    private sealed class SamePackName : IAgentPack
    {
        public string Name => "shared";
        public IReadOnlyList<PackToolset> Toolsets => [];
        public IFileProvider Prompts { get; } = new NullFileProvider();
        public IReadOnlyList<string> Requires => [];
    }

    /// <summary>A pack that takes settings, so only the host can build it.</summary>
    private sealed class SettingsPack(string setting) : IAgentPack
    {
        public string Name => $"settings-{setting.Length}";
        public IReadOnlyList<PackToolset> Toolsets => [];
        public IFileProvider Prompts { get; } = new NullFileProvider();
        public IReadOnlyList<string> Requires => [];
    }

    /// <summary>A pack type nothing can be built from.</summary>
    private abstract class AbstractPack : IAgentPack
    {
        public abstract string Name { get; }
        public IReadOnlyList<PackToolset> Toolsets => [];
        public IFileProvider Prompts { get; } = new NullFileProvider();
        public IReadOnlyList<string> Requires => [];
    }

    /// <summary>A second identity, named after the first.</summary>
    private sealed class OtherIdentity : IAgentIdentity
    {
        public string Name => "other";
        public IFileProvider Prompts { get; } = new NullFileProvider();
        public IReadOnlyList<string> Packs => [];
    }

    /// <summary>An identity that names the shared pack.</summary>
    private sealed class SoloIdentity : IAgentIdentity
    {
        public string Name => "solo";
        public IFileProvider Prompts { get; } = new NullFileProvider();
        public IReadOnlyList<string> Packs => ["shared"];
    }
}
