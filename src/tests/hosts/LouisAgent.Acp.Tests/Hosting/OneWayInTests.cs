using System.Reflection;

namespace LouisAgent.Acp.Tests.Hosting;

/// <summary>Rider's host has one way in: a program names its parts on the builder and runs the host it made.</summary>
public class OneWayInTests
{
    /// <summary>The host's only public call is the builder's run.</summary>
    [Test]
    public void TheHost_OffersOnlyTheBuildersRun() =>
        Assert.That(typeof(AcpHost).GetMethods(BindingFlags.Public | BindingFlags.Static).Select(method => method.Name),
            Is.EquivalentTo(new[] { nameof(AcpHost.RunAcpAsync) }));
}
