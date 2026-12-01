using LouisAgent.Acp.Config;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace LouisAgent.Acp.Tests.Config;

/// <summary>The ACP server's limits are read from their section; one out of range stops the start, naming it.</summary>
public class AcpLimitsTests
{
    /// <summary>A length the host sets is the one read; with none set, today's stays.</summary>
    [Test]
    public void TheLimits_AreReadFromTheirSection()
    {
        var set = AcpLimits.From(Settings(($"{AcpLimits.Section}:AttachmentCharacters", "7")));
        var unset = AcpLimits.From(Settings());

        Assert.That((set.AttachmentCharacters, unset.AttachmentCharacters), Is.EqualTo((7, 100_000)));
    }

    /// <summary>A length of no characters stops the start, naming its key.</summary>
    [Test]
    public void ALengthOutOfRange_StopsTheStart_NamingIt()
    {
        var settings = Settings(($"{AcpLimits.Section}:AttachmentCharacters", "0"));

        Assert.That(() => AcpLimits.From(settings),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("AttachmentCharacters"));
    }

    /// <summary>A host's configuration holding only the settings given.</summary>
    private static IConfiguration Settings(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
}
