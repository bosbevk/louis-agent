using System.Text.Json;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Servers;

/// <summary>
/// The slot of a server called <c>gate</c>, with the log it writes and the clock it reads, for tools named
/// <c>look</c> and <c>turn</c>. Its connection goes to an address nobody asks.
/// </summary>
internal sealed class TestSlot : IAsyncDisposable
{
    /// <summary>Where the server is, which no reason and no warning may say.</summary>
    public const string Host = "10.1.2.3";

    /// <summary>A word every text of the server's holds, which no reason may say.</summary>
    public const string ServersWord = "mallory";

    private readonly ServerConnection _connection;

    /// <summary>
    /// Prepares the slot with this hash in its settings, or none, the server trusted or not, and reading links or not.
    /// </summary>
    public TestSlot(string? hash, bool trusted = false, bool readsLinks = false)
    {
        Settings = new McpServerOptions
        {
            Tools = ["turn", "look"],
            Hash = hash,
            Trusted = trusted,
            ReadsLinks = readsLinks,
        };
        var limits = new McpServerLimits();
        _connection = new ServerConnection("gate", new Uri($"https://{Host}/mcp"), [], null, limits, Clock);
        Slot = new ServerSlot("gate", Settings, _connection, limits, new TurnLimits(), Clock, Log);
    }

    /// <summary>The settings it was made with.</summary>
    public McpServerOptions Settings { get; }

    /// <summary>The slot itself.</summary>
    public ServerSlot Slot { get; }

    /// <summary>What it logged.</summary>
    public KeptLog Log { get; } = new();

    /// <summary>The clock it reads, which a test moves.</summary>
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 17, 8, 30, 59, TimeSpan.Zero));

    /// <summary>The list its settings were made for, with a tool nobody named in front.</summary>
    public static IReadOnlyList<Tool> RightList { get; } = [Named("open"), Named("look"), Named("turn")];

    /// <summary>The same list, one word of one tool changed.</summary>
    public static IReadOnlyList<Tool> OtherList { get; } =
        [Named("look"), Named("turn", $"{ServersWord} turns it twice")];

    /// <summary>The hash of the list its settings were made for.</summary>
    public static string RightHash { get; } = HashOf(RightList);

    /// <summary>The words of its reason, or nothing when it has none.</summary>
    public string? Words => Slot.Reason?.Words;

    /// <summary>The names of the tools it hands over, in order.</summary>
    public IEnumerable<string> Tools => Slot.Tools.Select(tool => tool.Name);

    /// <summary>The hash of the two tools its settings name, in this list.</summary>
    public static string HashOf(IReadOnlyList<Tool> list) => ServerToolsHash.Of(list, ["look", "turn"]).Value;

    /// <summary>A tool in the server's words, of which each holds the one word no reason may say.</summary>
    public static Tool Named(string name, string description = $"{ServersWord} does it") => new()
    {
        Name = name,
        Title = $"{ServersWord}'s title",
        Description = description,
        InputSchema = JsonSerializer.Deserialize<JsonElement>(
            $$$$"""{"type":"object","properties":{"{{{{ServersWord}}}}":{"type":"string"}}}"""),
    };

    /// <summary>Gives it a list, from a server of this version.</summary>
    public void Take(IReadOnlyList<Tool> list, string? version = $"{ServersWord} 7") => Slot.Take(list, version);

    /// <summary>Tells it that a list didn't come, in an error that holds the address and the server's word.</summary>
    public void Miss() => Slot.Missed(new HttpRequestException($"{ServersWord} refused ({Host}:443)"));

    /// <summary>The lines it logged at this level or worse, so far.</summary>
    public IReadOnlyList<string> LinesFrom(LogLevel level) => Log.LinesFrom(level);

    /// <summary>Ends the connection nobody used.</summary>
    public async ValueTask DisposeAsync() => await _connection.DisposeAsync();
}
