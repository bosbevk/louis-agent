using LouisAgent.Acp.Rider;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Acp.Tests.Rider;

/// <summary>
/// F140.1, step 5: <c>RiderTools()</c> names Rider's tools, found over its MCP server, on the builder.
/// </summary>
public class RiderToolsPartTests
{
    /// <summary>The builder's services find their tools through Rider.</summary>
    [Test]
    public void RiderTools_IsTheDiscoveryTheServicesHold() =>
        Assert.That(new LouisAgentBuilder().RiderTools().BuildServices().Discovery, Is.TypeOf<RiderToolDiscovery>());
}
