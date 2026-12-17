using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Acceptance;

/// <summary>
/// Every list the connection reads is handed over before a call can use the client it came on, and a newer list is
/// never followed by an older one.
/// </summary>
public class ListsHandedOverTests
{
    /// <summary>A call that takes no arguments.</summary>
    private static readonly Dictionary<string, object?> Nothing = [];

    /// <summary>
    /// While the list of a client that was just opened is still being looked at, a call waits, and isn't sent once it
    /// is refused: whether an ask for the list opened the client or another call.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ACallDuringTheHandingOver_WaitsForIt(bool openedByAList)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        Task<CallToolResult>? during = null;
        var refuses = new Acceptance { IsAccepted = _ => false };
        refuses.WhileTaking = () =>
        {
            during = Task.Run(() => connection.CallAsync("look", Nothing, refuses, CancellationToken.None));

            // Long enough for a call that doesn't wait to be answered; one that does goes on after this.
            Task.WaitAny([during], TimeSpan.FromMilliseconds(500));
        };

        Task asked = openedByAList
            ? connection.ListAsync(refuses, CancellationToken.None)
            : connection.CallAsync("look", Nothing, refuses, CancellationToken.None);
        Exception? end = await EndOfAsync(asked);
        Exception? endDuring = await EndOfAsync(during ?? Task.CompletedTask);

        Assert.Multiple(() =>
        {
            Assert.That(end, openedByAList ? Is.Null : Is.TypeOf<ToolsNotAcceptedException>());
            Assert.That(endDuring, Is.TypeOf<ToolsNotAcceptedException>());
            Assert.That(server.Calls, Is.Empty);
        });
    }

    /// <summary>
    /// A list that was asked for on a client that was lost, and comes only after a new client's was refused, doesn't
    /// take the new one's place.
    /// </summary>
    [Test]
    public async Task AnOlderList_DoesNotReplaceANewerOne()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        var acceptance = new Acceptance { IsAccepted = list => list.Single().Name == "look" };
        await connection.ListAsync(acceptance, CancellationToken.None);

        // The next list waits at the server, and will still be the accepted one.
        var held = new HeldRequests(_ => true);
        bool isHeld = false;
        server.StepsIn = async (context, next) =>
        {
            string? asks = MadeUpServer.AsksOf(context);
            if (asks == RequestMethods.ToolsList && !isHeld)
            {
                isHeld = true;
                await held.StepInAsync(context, AnswerLookAsync);
            }
            else if (asks == RequestMethods.ToolsCall) context.Response.StatusCode = 500;
            else await next(context);
        };
        Task<IReadOnlyList<Tool>> older = connection.ListAsync(acceptance, CancellationToken.None);
        await held.Came;

        // A call loses the client, and the next one opens a new one, on which the server lists something else.
        Exception? lost = await EndOfAsync(CallAsync(connection, acceptance));
        server.Lists = _ => MadeUpServer.Page("other");
        Exception? refused = await EndOfAsync(CallAsync(connection, acceptance));
        held.LetGo();
        IReadOnlyList<Tool> olderList = await older.WaitAsync(HeldRequests.Patience);

        Assert.Multiple(() =>
        {
            Assert.That(lost, Is.Not.Null.And.Not.TypeOf<ToolsNotAcceptedException>());
            Assert.That(refused, Is.TypeOf<ToolsNotAcceptedException>());
            Assert.That(olderList.Single().Name, Is.EqualTo("look"));
            Assert.That(acceptance.Taken, Is.EqualTo(new[] { "look", "other" }));
        });
    }

    /// <summary>
    /// Once its list is refused a server is asked for nothing by a call, and its client is kept for the next list.
    /// </summary>
    [Test]
    public async Task ARefusedCall_AsksNothing_AndKeepsTheClient()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        bool isAccepted = false;
        var acceptance = new Acceptance { IsAccepted = _ => isAccepted };

        Exception? opening = await EndOfAsync(CallAsync(connection, acceptance));
        int requests = server.Requests.Count;
        Exception? after = await EndOfAsync(CallAsync(connection, acceptance));
        int requestsAfter = server.Requests.Count;
        isAccepted = true;
        await connection.ListAsync(acceptance, CancellationToken.None);
        Exception? accepted = await EndOfAsync(CallAsync(connection, acceptance));

        Assert.Multiple(() =>
        {
            Assert.That(opening, Is.TypeOf<ToolsNotAcceptedException>());
            Assert.That(after, Is.TypeOf<ToolsNotAcceptedException>());
            Assert.That(requestsAfter, Is.EqualTo(requests));
            Assert.That(accepted, Is.Null);
            Assert.That(server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1), "one client did it all");
        });
    }

    /// <summary>A call of the one tool, with nothing in it.</summary>
    private static Task<CallToolResult> CallAsync(ServerConnection connection, IToolsAcceptance acceptance) =>
        connection.CallAsync("look", Nothing, acceptance, CancellationToken.None);

    /// <summary>Answers a list with the one tool <c>look</c>, whatever the server lists by now.</summary>
    private static Task AnswerLookAsync(HttpContext context) => MadeUpServer.WriteResultAsync(context,
        """{"resultType":"complete","tools":[{"name":"look","inputSchema":{"type":"object"}}]}""");

    /// <summary>What an ask ended with, or nothing when it went well.</summary>
    private static async Task<Exception?> EndOfAsync(Task asked)
    {
        try
        {
            await asked.WaitAsync(HeldRequests.Patience);
            return null;
        }
        catch (Exception thrown)
        {
            return thrown;
        }
    }

    /// <summary>A person's word on each list, which the test writes, kept as a slot keeps it.</summary>
    private sealed class Acceptance : IToolsAcceptance
    {
        private readonly List<string> _taken = [];
        private volatile bool _isRefused;

        /// <summary>Whether a list is the accepted one.</summary>
        public required Func<IReadOnlyList<Tool>, bool> IsAccepted { get; init; }

        /// <summary>What happens while the first list is looked at, before anything is said of it.</summary>
        public Action WhileTaking { get; set; } = () => { };

        /// <summary>The first tool of each list that was handed over, in order.</summary>
        public IReadOnlyList<string> Taken => _taken;

        /// <inheritdoc />
        public void Take(IReadOnlyList<Tool> list, string? version)
        {
            if (_taken.Count == 0) WhileTaking();
            _taken.Add(list[0].Name);
            _isRefused = !IsAccepted(list);
        }

        /// <inheritdoc />
        public void ThrowIfRefused()
        {
            if (_isRefused) throw new ToolsNotAcceptedException("gate");
        }
    }
}
