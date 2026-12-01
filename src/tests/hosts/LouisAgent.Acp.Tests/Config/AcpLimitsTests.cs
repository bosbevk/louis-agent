using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Acp.Tests.Config;

/// <summary>
/// The ACP server's limits are read by its part from their section; one out of range stops the start, naming it.
/// </summary>
public class AcpLimitsTests
{
    /// <summary>A length the host sets is the one read; with none set, today's stays.</summary>
    [Test]
    public void TheLimits_AreReadFromTheirSection()
    {
        var set = Limits(($"{AcpLimits.Section}:AttachmentCharacters", "7"));
        var unset = Limits();

        Assert.That((set.AttachmentCharacters, unset.AttachmentCharacters), Is.EqualTo((7, 100_000)));
    }

    /// <summary>A length of no characters stops the start, naming its key.</summary>
    [Test]
    public void ALengthOutOfRange_StopsTheStart_NamingIt() =>
        Assert.That(() => Limits(($"{AcpLimits.Section}:AttachmentCharacters", "0")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("AttachmentCharacters"));

    /// <summary>The part records its section with its options type.</summary>
    [Test]
    public void TheAcpSection_IsRecorded()
    {
        var agent = new LouisAgentBuilder();

        agent.Acp();

        Assert.That(Sections.BoundIn(agent.Services),
            Is.EqualTo(new[] { new BoundSection(AcpLimits.Section, typeof(AcpLimits)) }));
    }

    /// <summary>The limits the part binds from a configuration holding only the settings given.</summary>
    private static AcpLimits Limits(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        var agent = new LouisAgentBuilder(new ServiceCollection(), configuration).Acp();
        agent.Services.AddSingleton<IConfiguration>(configuration);
        using var provider = agent.Services.BuildServiceProvider();
        return provider.GetRequiredService<AcpLimits>();
    }
}
