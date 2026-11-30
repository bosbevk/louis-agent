using System.Reflection;

namespace LouisAgent.Mcp.Tests.Hosting;

/// <summary>
/// The MCP server's host has one way in: a program asks for the builder its transport needs, names its parts on it,
/// and runs the host it made.
/// </summary>
public class OneWayInTests
{
    /// <summary>The host's only public calls are the builder for the transport and the builder's run.</summary>
    [Test]
    public void TheHost_OffersOnlyTheBuildersWay() =>
        Assert.That(typeof(McpHost).GetMethods(BindingFlags.Public | BindingFlags.Static).Select(method => method.Name),
            Is.EquivalentTo(new[] { nameof(McpHost.CreateBuilder), nameof(McpHost.RunMcpAsync) }));
}
