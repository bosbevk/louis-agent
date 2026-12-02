using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Settings;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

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

    /// <summary>A section bound the one way is recorded, and its bound value is handed out by type.</summary>
    [Test]
    public void ASectionBound_IsRecorded_AndItsValueGivenByType()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([KeyValuePair.Create<string, string?>("Sample:Count", "3")])
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        SettingsSection.Bind<SampleOptions, SampleChecks>(services, "Sample");
        using var provider = services.BuildServiceProvider();

        Assert.Multiple(() =>
        {
            Assert.That(Sections.BoundIn(services),
                Is.EqualTo(new[] { new BoundSection("Sample", typeof(SampleOptions)) }));
            Assert.That(provider.GetRequiredService<SampleOptions>().Count, Is.EqualTo(3));
        });
    }

    /// <summary>A value its check refuses stops the host as it starts, not at the first reader.</summary>
    [Test]
    public void AValueItsCheckRefuses_StopsTheStart()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Configuration = new ConfigurationManager()
        });
        builder.Configuration.AddInMemoryCollection([KeyValuePair.Create<string, string?>("Sample:Count", "0")]);
        SettingsSection.Bind<SampleOptions, SampleChecks>(builder.Services, "Sample");
        using var host = builder.Build();

        Assert.That(async () => await host.StartAsync(),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Sample:Count"));
    }

    /// <summary>A part's settings, as small as one can be.</summary>
    public sealed class SampleOptions
    {
        /// <summary>A number the check holds above zero.</summary>
        public int Count { get; set; } = 1;
    }

    /// <summary>The check of the sample: a count of zero or less is refused, naming its key.</summary>
    private sealed class SampleChecks : IValidateOptions<SampleOptions>
    {
        /// <summary>Refuses a count that isn't above zero.</summary>
        public ValidateOptionsResult Validate(string? name, SampleOptions options) =>
            options.Count > 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail("Sample:Count");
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
