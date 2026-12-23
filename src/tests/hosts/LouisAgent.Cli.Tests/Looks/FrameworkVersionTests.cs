using System.Reflection;
using LouisAgent.Cli.Looks;
using LouisAgent.Core.Agent;

namespace LouisAgent.Cli.Tests.Looks;

/// <summary>The version a chat shows for louis-agent is the engine's own, as a person would look it up.</summary>
public class FrameworkVersionTests
{
    /// <summary>A build puts the commit after the version, which says nothing to a person.</summary>
    [TestCase("0.3.2+4b44af00ba526cf6e4b3b35527c4809c77105dd4", "0.3.2")]
    [TestCase("0.4.0-beta.1+4b44af00b", "0.4.0-beta.1")]
    [TestCase("0.3.2", "0.3.2")]
    [TestCase("", "")]
    public void TheCommit_IsLeftOut(string built, string shown) =>
        Assert.That(FrameworkVersion.Shorten(built), Is.EqualTo(shown));

    /// <summary>It is read from the engine that runs, so nobody types it.</summary>
    [Test]
    public void ItIsTheEnginesOwn()
    {
        string built = typeof(AgentEngine).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        string shown = FrameworkVersion.Read();

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.Not.Empty.And.Not.Contain("+"));
            Assert.That(built, Does.StartWith(shown));
        });
    }
}
