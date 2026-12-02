using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Settings;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Tests.Hosting.Builder.PackSettings;

/// <summary>
/// A pack asked for by its type takes its settings from its own section of the host's configuration: what the host
/// sets reaches it, a missing section keeps the defaults, and a value out of range stops the program, naming its key.
/// </summary>
public class PackOptionsBindingTests
{
    /// <summary>
    /// The value the host sets in the pack's section is the one the pack is made with, and kept on its services.
    /// </summary>
    [Test]
    public void ThePacksSection_ReachesThePack()
    {
        var services = new ServiceCollection();

        var pack = PackFrom(services, ("Packs:Sample:Most", "3"));

        Assert.That((pack.Options.Most, services.Count(s => s.ImplementationInstance == pack.Options)),
            Is.EqualTo((3, 1)));
    }

    /// <summary>With no section, the pack is made with its defaults.</summary>
    [Test]
    public void AMissingSection_KeepsTheDefaults() =>
        Assert.That(PackFrom(new ServiceCollection()).Options.Most, Is.EqualTo(5));

    /// <summary>
    /// A constructor that takes the pack's settings and something optional is used, the optional part left at its
    /// default.
    /// </summary>
    [Test]
    public void AnOptionalParameter_IsLeftAtItsDefault()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Packs:Sample:Most", "2")])
            .Build();

        var catalog = new LouisAgentBuilder(new ServiceCollection(), configuration).AddPack<OptionalPack>()
            .BuildCatalog();

        var pack = catalog.Packs.OfType<OptionalPack>().Single();
        Assert.That((pack.Options.Most, pack.Note), Is.EqualTo((2, "none")));
    }

    /// <summary>A value out of its range stops the program as the catalogue is built, naming its key.</summary>
    [Test]
    public void AValueOutOfRange_StopsTheStart_NamingItsKey() =>
        Assert.That(() => PackFrom(new ServiceCollection(), ("Packs:Sample:Most", "0")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Packs:Sample:Most"));

    /// <summary>
    /// A settings type that names another type as itself stops the catalogue being built, naming the type and the rule
    /// it breaks, before anything is bound.
    /// </summary>
    [Test]
    public void SettingsThatNameAnotherType_StopTheBuild_NamingTheRule()
    {
        var builder = new LouisAgentBuilder(new ServiceCollection(), new ConfigurationBuilder().Build());

        Assert.That(() => builder.AddPack<BorrowedPack>().BuildCatalog(),
            Throws.TypeOf<AgentCatalogException>().With.Message
                .Contains("'BorrowedOptions'").And.Message.Contains("IPackOptions<SampleOptions>")
                .And.Message.Contains("BorrowedOptions : IPackOptions<BorrowedOptions>"));
    }

    /// <summary>
    /// The sample pack, asked for by its type on a builder over a configuration holding only these settings.
    /// </summary>
    private static SamplePack PackFrom(IServiceCollection services, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        var catalog = new LouisAgentBuilder(services, configuration).AddPack<SamplePack>().BuildCatalog();
        return catalog.Packs.OfType<SamplePack>().Single();
    }

    /// <summary>A pack's settings: the most it does at once, five unless the host says so, at least one.</summary>
    public sealed class SampleOptions : IPackOptions<SampleOptions>
    {
        /// <summary>Its section.</summary>
        public static string Section => "Packs:Sample";

        /// <summary>The most it does at once.</summary>
        [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
        public int Most { get; set; } = 5;
    }

    /// <summary>
    /// Settings that name the sample's type where their own belongs, which the compiler lets through.
    /// </summary>
    public sealed class BorrowedOptions : IPackOptions<SampleOptions>
    {
        /// <summary>Its section.</summary>
        public static string Section => "Packs:Borrowed";
    }

    /// <summary>A pack that takes the borrowed settings.</summary>
    public sealed class BorrowedPack(BorrowedOptions options) : IAgentPack
    {
        /// <summary>The settings it was made with.</summary>
        public BorrowedOptions Options { get; } = options;

        /// <summary>Its name.</summary>
        public string Name => "borrowed";

        /// <summary>No toolsets.</summary>
        public IReadOnlyList<PackToolset> Toolsets => [];

        /// <summary>No prompts.</summary>
        public IFileProvider Prompts { get; } = new NullFileProvider();

        /// <summary>Needs no other pack.</summary>
        public IReadOnlyList<string> Requires => [];
    }

    /// <summary>A pack that takes its settings and, optionally, a note.</summary>
    public sealed class OptionalPack(SampleOptions options, string note = "none") : IAgentPack
    {
        /// <summary>The settings it was made with.</summary>
        public SampleOptions Options { get; } = options;

        /// <summary>The note it was made with.</summary>
        public string Note { get; } = note;

        /// <summary>Its name.</summary>
        public string Name => "optional";

        /// <summary>No toolsets.</summary>
        public IReadOnlyList<PackToolset> Toolsets => [];

        /// <summary>No prompts.</summary>
        public IFileProvider Prompts { get; } = new NullFileProvider();

        /// <summary>Needs no other pack.</summary>
        public IReadOnlyList<string> Requires => [];
    }

    /// <summary>A pack that takes its settings in its constructor.</summary>
    public sealed class SamplePack(SampleOptions options) : IAgentPack
    {
        /// <summary>The settings it was made with.</summary>
        public SampleOptions Options { get; } = options;

        /// <summary>Its name.</summary>
        public string Name => "sample";

        /// <summary>No toolsets.</summary>
        public IReadOnlyList<PackToolset> Toolsets => [];

        /// <summary>No prompts.</summary>
        public IFileProvider Prompts { get; } = new NullFileProvider();

        /// <summary>Needs no other pack.</summary>
        public IReadOnlyList<string> Requires => [];
    }
}
