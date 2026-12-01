using LouisAgent.Composition.Packs;
using LouisAgent.Composition.Packs.Settings;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Tests.Config.Settings;

/// <summary>
/// Every section a host's builder binds is written down on its services, with the options type it binds into, so a
/// program's settings can be listed from what it composes without building or running it.
/// </summary>
public class BoundSectionTests
{
    /// <summary>Core's three sections and a pack's own are each recorded once, with their options types.</summary>
    [Test]
    public void CoresSectionsAndAPacksOwn_AreRecorded_EachOnce()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Configuration = new ConfigurationManager()
        });

        builder.AddLouisAgent(agent => agent.AddPack<RecordedPack>());

        Assert.That(Sections.BoundIn(builder.Services), Is.EquivalentTo(new[]
        {
            new BoundSection(CoreSettingsBinding.AgentSection, typeof(AgentOptions)),
            new BoundSection(CoreSettingsBinding.LlmSection, typeof(LlmSettings)),
            new BoundSection(CoreSettingsBinding.LimitsSection, typeof(EngineLimits)),
            new BoundSection(RecordedOptions.Section, typeof(RecordedOptions))
        }));
    }

    /// <summary>A pack's settings, in a section of their own.</summary>
    public sealed class RecordedOptions : IPackOptions<RecordedOptions>
    {
        /// <summary>Its section.</summary>
        public static string Section => "Packs:Recorded";

        /// <summary>Its one setting.</summary>
        public int Most { get; set; } = 5;
    }

    /// <summary>A pack that takes those settings.</summary>
    public sealed class RecordedPack(RecordedOptions options) : IAgentPack
    {
        /// <summary>The settings it was made with.</summary>
        public RecordedOptions Options { get; } = options;

        /// <summary>Its name.</summary>
        public string Name => "recorded";

        /// <summary>No toolsets.</summary>
        public IReadOnlyList<PackToolset> Toolsets => [];

        /// <summary>No prompts.</summary>
        public IFileProvider Prompts { get; } = new NullFileProvider();

        /// <summary>Needs no other pack.</summary>
        public IReadOnlyList<string> Requires => [];
    }
}
