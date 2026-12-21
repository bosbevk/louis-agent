using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Mcp.Tests.Listing.Checks;

/// <summary>
/// The watch reads each server's pins as it is made. A pin that can't be read, which the start checks refuse first,
/// is refused here too, in words that name its key.
/// </summary>
public class ServerWatchPinsTests
{
    /// <summary>A pin that isn't one is refused naming its place in the settings.</summary>
    [Test]
    public void APinThatCantBeRead_IsRefused_NamingItsKey()
    {
        var settings = new McpServersOptions
        {
            Servers = new Dictionary<string, McpServerOptions>
            {
                ["gate"] = new()
                {
                    Address = "https://10.1.2.3/mcp",
                    Tools = ["look"],
                    Pins = [new string('a', 64), "not a pin"],
                },
            },
        };
        using var log = new KeptLog();

        var refused = Assert.Throws<FormatException>(() => new ServerWatch(settings, null, new McpServerLimits(),
            new TurnLimits(), new WaitingClock(), new Logger<ServerWatch>(log)));

        Assert.That(refused.Message, Does.Contain("McpServers:Servers:gate:Pins:1").And.Not.Contain("not a pin"));
    }
}
