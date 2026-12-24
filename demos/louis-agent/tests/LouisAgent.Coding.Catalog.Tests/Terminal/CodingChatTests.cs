using LouisAgent.Cli.Lines;
using LouisAgent.CodingCli;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Coding.Tests.Terminal;

/// <summary>What the coding agent's chat in the terminal asks of the framework's.</summary>
public class CodingChatTests
{
    /// <summary>
    /// The chat has room for a line above a half-typed message, so what its long tasks log shows without an Enter.
    /// </summary>
    [Test]
    public void TheChat_ShowsLinesWhileAPersonTypes()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();

        builder.AddLouisAgent(CodingCliComposition.Compose);

        Assert.That(builder.Services.Select(service => service.ServiceType), Does.Contain(typeof(ChatLines)));
    }
}
