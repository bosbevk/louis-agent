using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Mcp.Config;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Core.Mcp.Tests.Config.Credentials;

/// <summary>
/// What a server's pins become when two configuration sources both name some. .NET reads a list item by item, so a
/// later source's shorter list replaces the first places of an earlier one and leaves the rest, which matters when a
/// pin is taken out.
/// </summary>
public class PinsFromTwoSourcesTests
{
    private const string First = "1111111111111111111111111111111111111111111111111111111111111111";
    private const string Second = "2222222222222222222222222222222222222222222222222222222222222222";
    private const string Later = "3333333333333333333333333333333333333333333333333333333333333333";

    /// <summary>
    /// A file with two pins and a later source with one: the one replaces the first place and the second pin stays,
    /// so a pin taken out in a later file is still trusted.
    /// </summary>
    [Test]
    public void ALaterSourceWithFewerPins_LeavesTheEarlierOnesInTheRest()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [PinKey(0)] = First,
                [PinKey(1)] = Second,
            })
            .AddInMemoryCollection(new Dictionary<string, string?> { [PinKey(0)] = Later })
            .Build();

        List<string> pins = PinsOf(configuration);

        Assert.That(pins, Is.EqualTo(new[] { Later, Second }));
    }

    /// <summary>One source alone gives exactly the pins it names, in order.</summary>
    [Test]
    public void OneSource_GivesItsPinsAsWritten()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [PinKey(0)] = First,
                [PinKey(1)] = Second,
            })
            .Build();

        Assert.That(PinsOf(configuration), Is.EqualTo(new[] { First, Second }));
    }

    /// <summary>The key of the pin in this place of the server called <c>gate</c>.</summary>
    private static string PinKey(int place) =>
        $"{McpServersOptions.KeyOf("gate", nameof(McpServerOptions.Pins))}:{place}";

    /// <summary>The pins the host's own binding of the servers' section gives the server called <c>gate</c>.</summary>
    private static List<string> PinsOf(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        SettingsSection.Bind<McpServersOptions>(services, McpServersOptions.Section);
        using ServiceProvider provider = services.BuildServiceProvider();
        return provider.GetRequiredService<McpServersOptions>().Servers["gate"].Pins;
    }
}
