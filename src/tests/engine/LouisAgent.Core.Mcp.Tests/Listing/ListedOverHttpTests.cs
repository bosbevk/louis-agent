using System.Text.Json;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Listing;

/// <summary>
/// What the hash and the slot are given by a real server over HTTP: the same hash as at the server's own side, the
/// server's version, and real failures, whose words name the address.
/// </summary>
public class ListedOverHttpTests
{
    /// <summary>
    /// A server's own test can hold a product's setting to its list, since the way over HTTP, which may escape a
    /// letter in another way, doesn't change the hash.
    /// </summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task TheHash_IsTheSameAtBothEnds(HttpServerSessionMode sessions)
    {
        var look = new Tool
        {
            Name = "look",
            Title = "né 漢字 \U0001F600",
            Description = "It's <b>\"here\"</b>\n&",
            InputSchema = JsonSerializer.Deserialize<JsonElement>(
                """{ "type":"object", "z":1.0, "a":[1e2, null, {}], "title":"It's <b> né 漢 😀 \/" }"""),
            OutputSchema = JsonSerializer.Deserialize<JsonElement>("true"),
            Annotations = new ToolAnnotations { DestructiveHint = false },
        };
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        server.Lists = _ => new ListToolsResult { Tools = [look] };
        await using ServerConnection connection = server.Connect();

        IReadOnlyList<Tool> listed = await connection.ListAsync(CancellationToken.None);

        Assert.That(ServerToolsHash.Of(listed, ["look"]), Is.EqualTo(ServerToolsHash.Of([look], ["look"])));
    }

    /// <summary>A list comes with the server's version, and with the new one after a restart.</summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task TheVersion_IsTheOneTheServerGives(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        var told = new AcceptsEveryList();

        await connection.ListAsync(told, CancellationToken.None);
        string? first = told.Version;
        await server.StopAsync();
        Assert.That(() => connection.ListAsync(told, CancellationToken.None), Throws.Exception);
        server.Version = "2.0";
        await server.StartAgainAsync();
        await connection.ListAsync(told, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo("1.0"));
            Assert.That(told.Version, Is.EqualTo("2.0"));
        });
    }

    /// <summary>
    /// A text that is no Unicode fails the whole list before a slot sees it, in a description and in a schema.
    /// </summary>
    [TestCase("""{"name":"look","description":"\ud800","inputSchema":{"type":"object"}}""")]
    [TestCase("""{"name":"look","inputSchema":{"type":"object","title":"\ud800"}}""")]
    [TestCase("""{"name":"look","inputSchema":{"type":"object","\ud800":1}}""")]
    public async Task AListThatIsNoUnicode_NeverComes(string tool)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        string listed = tool.Replace("""\ud800""", """é""");
        server.StepsIn = (context, next) => MadeUpServer.AsksOf(context) == RequestMethods.ToolsList
            ? MadeUpServer.WriteResultAsync(context, $$"""{"resultType":"complete","tools":[{{listed}}]}""")
            : next(context);

        // The same list with a letter in that place does come, so it is the text that fails it.
        IReadOnlyList<Tool> withALetter = await connection.ListAsync(CancellationToken.None);
        listed = tool;

        Assert.Multiple(() =>
        {
            Assert.That(withALetter, Has.Count.EqualTo(1));
            Assert.That(() => connection.ListAsync(CancellationToken.None), Throws.Exception);
        });
    }

    /// <summary>.NET's error names the address of a server that is off, and only a developer's line has it.</summary>
    [Test]
    public async Task ARealFailure_KeepsItsAddressOutOfTheReasonAndTheWarning()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        using var log = new KeptLog();
        var settings = new McpServerOptions { Tools = ["look"] };
        var slot = new ServerSlot("gate", settings, connection, new McpServerLimits(), new TurnLimits(),
            TimeProvider.System, log);
        await server.StopAsync();

        slot.Missed(Assert.CatchAsync(() => connection.ListAsync(CancellationToken.None))!);

        string port = $"{server.Address.Port}";
        Assert.Multiple(() =>
        {
            Assert.That(slot.Reason?.Words, Is.Not.Null.And.Not.Contain(port).And.Not.Contain("127.0.0.1"));
            Assert.That(log.LinesFrom(LogLevel.Information), Has.Count.EqualTo(1).And.None.Contains(port));
            Assert.That(log.LinesFrom(LogLevel.Debug), Has.One.Contains(port));
        });
    }
}
