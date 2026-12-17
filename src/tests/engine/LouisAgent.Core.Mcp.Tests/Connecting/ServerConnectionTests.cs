using System.Text.Json;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting;

/// <summary>
/// A connection gives a server's list back whole, on one client that is opened at the first need, and a caller who
/// gives up never takes the list away from another.
/// </summary>
public class ServerConnectionTests
{
    private MadeUpServer _server = null!;

    /// <summary>Starts a server for the test.</summary>
    [SetUp]
    public async Task StartAServer() => _server = await MadeUpServer.StartAsync();

    /// <summary>Stops it.</summary>
    [TearDown]
    public async Task StopTheServer() => await _server.DisposeAsync();

    /// <summary>The list comes back with the server's own words, schema and hints.</summary>
    [Test]
    public async Task TheList_ComesBack_AsTheServerGaveIt()
    {
        var look = new Tool
        {
            Name = "look",
            Title = "Look",
            Description = "Takes a picture.",
            Annotations = new ToolAnnotations { ReadOnlyHint = true },
        };
        _server.Lists = _ => new ListToolsResult { Tools = [look] };
        await using ServerConnection connection = _server.Connect();

        IReadOnlyList<Tool> tools = await connection.ListAsync(CancellationToken.None);

        Assert.That(tools, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(tools[0].Name, Is.EqualTo("look"));
            Assert.That(tools[0].Title, Is.EqualTo("Look"));
            Assert.That(tools[0].Description, Is.EqualTo("Takes a picture."));
            Assert.That(tools[0].Annotations?.ReadOnlyHint, Is.True);
            Assert.That(tools[0].Annotations?.DestructiveHint, Is.Null, "a hint that wasn't given stays unsaid");
        });
    }

    /// <summary>A list that comes in pages comes back whole and in order.</summary>
    [Test]
    public async Task AListInPages_ComesBackWhole()
    {
        _server.Lists = asked => asked?.Cursor switch
        {
            null => MadeUpServer.Page(["look"], "second"),
            "second" => MadeUpServer.Page(["turn"], "third"),
            _ => MadeUpServer.Page("speak"),
        };
        await using ServerConnection connection = _server.Connect();

        IReadOnlyList<Tool> tools = await connection.ListAsync(CancellationToken.None);

        Assert.That(tools.Select(tool => tool.Name), Is.EqualTo(new[] { "look", "turn", "speak" }));
    }

    /// <summary>A tool whose header is declared wrong is left out, as MCP asks, and the others come.</summary>
    [Test]
    public async Task AToolWithAWrongHeader_IsLeftOut_AndTheOthersCome()
    {
        const string wrong = """
                             {"type":"object","properties":{"to":{"type":"string","x-mcp-header":"not a header"}}}
                             """;
        using var schema = JsonDocument.Parse(wrong);
        var send = new Tool
        {
            Name = "send",
            InputSchema = schema.RootElement.Clone(),
        };
        _server.Lists = _ => new ListToolsResult { Tools = [send, new Tool { Name = "look" }] };
        await using ServerConnection connection = _server.Connect();

        IReadOnlyList<Tool> tools = await connection.ListAsync(CancellationToken.None);

        Assert.That(tools.Select(tool => tool.Name), Is.EqualTo(new[] { "look" }));
    }

    /// <summary>The first list opens a client and asks once; the next asks again on the same client.</summary>
    [Test]
    public async Task EachList_AsksOnce_OnOneClient()
    {
        await using ServerConnection connection = _server.Connect();

        await connection.ListAsync(CancellationToken.None);
        int afterTheFirst = _server.CountOf(RequestMethods.ToolsList);
        _server.Lists = _ => MadeUpServer.Page("turn");
        IReadOnlyList<Tool> second = await connection.ListAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(afterTheFirst, Is.EqualTo(1), "a new client lists once");
            Assert.That(_server.CountOf(RequestMethods.ToolsList), Is.EqualTo(2), "the second list is asked again");
            Assert.That(second.Select(tool => tool.Name), Is.EqualTo(new[] { "turn" }), "and is the server's newest");
            Assert.That(_server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1), "on the one client");
        });
    }

    /// <summary>Two who need the server at once share one client.</summary>
    [Test]
    public async Task TwoCallersAtOnce_OpenOneClient()
    {
        var opening = HeldRequests.Asking(RequestMethods.ServerDiscover);
        _server.StepsIn = opening.StepInAsync;
        await using ServerConnection connection = _server.Connect();

        Task<IReadOnlyList<Tool>> first = connection.ListAsync(CancellationToken.None);
        Task<IReadOnlyList<Tool>> second = connection.ListAsync(CancellationToken.None);
        await opening.Came;
        opening.LetGo();
        IReadOnlyList<Tool>[] lists = await Task.WhenAll(first, second).WaitAsync(HeldRequests.Patience);

        Assert.Multiple(() =>
        {
            Assert.That(lists.Select(list => list.Count), Is.All.EqualTo(1));
            Assert.That(_server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1));
        });
    }

    /// <summary>One who waits for the client and gives up leaves at once, and the other still gets the list.</summary>
    [Test]
    public async Task AWaitingCallerWhoGivesUp_LeavesTheOtherItsList()
    {
        var opening = HeldRequests.Asking(RequestMethods.ServerDiscover);
        _server.StepsIn = opening.StepInAsync;
        await using ServerConnection connection = _server.Connect();
        using var givesUp = new CancellationTokenSource();

        Task<IReadOnlyList<Tool>> opener = connection.ListAsync(CancellationToken.None);
        await opening.Came;
        Task<IReadOnlyList<Tool>> waiter = connection.ListAsync(givesUp.Token);
        await givesUp.CancelAsync();

        Assert.That(async () => await waiter.WaitAsync(HeldRequests.Patience),
            Throws.InstanceOf<OperationCanceledException>(), "the one who gave up is told so before it is open");
        opening.LetGo();
        IReadOnlyList<Tool> tools = await opener.WaitAsync(HeldRequests.Patience);
        Assert.Multiple(() =>
        {
            Assert.That(tools, Has.Count.EqualTo(1));
            Assert.That(_server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1));
        });
    }

    /// <summary>The one who was opening gives up, and the one who waited opens a client of its own.</summary>
    [Test]
    public async Task AnOpeningCallerWhoGivesUp_LeavesTheNextToOpen()
    {
        var opening = HeldRequests.Asking(RequestMethods.ServerDiscover);
        _server.StepsIn = opening.StepInAsync;
        await using ServerConnection connection = _server.Connect();
        using var givesUp = new CancellationTokenSource();

        Task<IReadOnlyList<Tool>> opener = connection.ListAsync(givesUp.Token);
        await opening.Came;
        Task<IReadOnlyList<Tool>> waiter = connection.ListAsync(CancellationToken.None);
        _server.StepsIn = null;
        await givesUp.CancelAsync();

        Assert.That(async () => await opener.WaitAsync(HeldRequests.Patience),
            Throws.InstanceOf<OperationCanceledException>());
        IReadOnlyList<Tool> tools = await waiter.WaitAsync(HeldRequests.Patience);
        Assert.Multiple(() =>
        {
            Assert.That(tools, Has.Count.EqualTo(1));
            Assert.That(_server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(2));
        });
    }

    /// <summary>A caller who gives up on its list is told so, and the client is kept for the next.</summary>
    [Test]
    public async Task ACallerWhoGivesUpOnAList_LeavesTheClientOpen()
    {
        await using ServerConnection connection = _server.Connect();
        await connection.ListAsync(CancellationToken.None);
        var listing = HeldRequests.Asking(RequestMethods.ToolsList);
        _server.StepsIn = listing.StepInAsync;
        using var givesUp = new CancellationTokenSource();

        Task<IReadOnlyList<Tool>> asked = connection.ListAsync(givesUp.Token);
        await listing.Came;
        await givesUp.CancelAsync();

        Assert.That(async () => await asked.WaitAsync(HeldRequests.Patience),
            Throws.InstanceOf<OperationCanceledException>());
        listing.LetGo();
        await connection.ListAsync(CancellationToken.None);
        Assert.That(_server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1));
    }

    /// <summary>A server that keeps sessions is asked for one, and it is ended with the connection.</summary>
    [Test]
    public async Task AServerWithSessions_GetsItsGoodbye()
    {
        await using MadeUpServer stateful = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        ServerConnection connection = stateful.Connect();

        IReadOnlyList<Tool> tools = await connection.ListAsync(CancellationToken.None);
        int endedBefore = stateful.CountOf(HttpMethod.Delete);
        await connection.DisposeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(tools, Has.Count.EqualTo(1));
            Assert.That(stateful.CountOf(RequestMethods.Initialize), Is.EqualTo(1));
            Assert.That(endedBefore, Is.Zero);
            Assert.That(stateful.CountOf(HttpMethod.Delete), Is.EqualTo(1));
        });
    }
}
