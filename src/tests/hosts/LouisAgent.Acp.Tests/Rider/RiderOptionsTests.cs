using LouisAgent.Acp.Rider;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Acp.Tests.Rider;

/// <summary>
/// Rider's settings, the host's <c>Acp:Rider</c> section: Rider's default port, discovery on and no project path when
/// nothing is set, and each read as given otherwise.
/// </summary>
public class RiderOptionsTests
{
    /// <summary>Rider's settings bound from these keys of the section.</summary>
    private static RiderOptions With(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s =>
                KeyValuePair.Create<string, string?>($"{RiderOptions.Section}:{s.Key}", s.Value)))
            .Build();
        return RiderOptions.From(configuration);
    }

    /// <summary>Nothing set: Rider's default port, discovery on, and no project path.</summary>
    [Test]
    public void Unset_MeansRidersDefaultPort_DiscoveryOn_NoProjectPath()
    {
        var options = With();

        Assert.That((options.Endpoint, options.AutoDiscover, options.ProjectPath),
            Is.EqualTo((RiderOptions.DefaultEndpoint, true, (string?)null)));
    }

    /// <summary>Each setting is read as given, and a blank project path is none.</summary>
    [Test]
    public void TheSettings_AreRead()
    {
        var options = With(("Endpoint", "http://rider:1234/"), ("AutoDiscover", "false"),
            ("ProjectPath", "/home/louis/repo"));
        var blank = With(("ProjectPath", " "));

        Assert.That((options.Endpoint, options.AutoDiscover, options.ProjectPath, blank.ProjectPath),
            Is.EqualTo(("http://rider:1234/", false, "/home/louis/repo", (string?)null)));
    }

    /// <summary>A blank endpoint is none, so Rider is asked on its default port.</summary>
    [Test]
    public void ABlankEndpoint_IsRidersDefaultPort() =>
        Assert.That(With(("Endpoint", " ")).Endpoint, Is.EqualTo(RiderOptions.DefaultEndpoint));
}
