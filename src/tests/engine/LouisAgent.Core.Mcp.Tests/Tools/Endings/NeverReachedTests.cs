using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools.Endings;

/// <summary>
/// A call no connection was made for is told as one that didn't run, on real failures of real sockets. The raw failure,
/// address and all, is in the log for a developer and nowhere else.
/// </summary>
public class NeverReachedTests
{
    /// <summary>A server that is off when it is first needed.</summary>
    [Test]
    public async Task AServerThatIsOff_DidNotRunIt()
    {
        Uri nobody = await LoopbackListener.FindNobodyAsync();

        await AssertNeverReachedAsync(nobody, $"{nobody.Port}");
    }

    /// <summary>A server whose name nobody knows; the name is one that is kept free for this.</summary>
    [Test]
    public async Task AServerWhoseNameNobodyKnows_DidNotRunIt() =>
        await AssertNeverReachedAsync(new Uri("http://gate.invalid/mcp"), "gate.invalid");

    /// <summary>A server whose certificate nobody trusts.</summary>
    [Test]
    public async Task AServerNobodyTrusts_DidNotRunIt()
    {
        await using LoopbackListener impostor = LoopbackListener.ThatNobodyTrusts();

        await AssertNeverReachedAsync(impostor.Address, "certificate");
    }

    /// <summary>
    /// An address that takes the connection and swallows what comes: the connect limit, the real one of the sockets,
    /// ends it long before the call's, which here never comes.
    /// </summary>
    [Test]
    public async Task AnAddressThatSwallowsTheConnection_DidNotRunIt()
    {
        await using LoopbackListener hole = LoopbackListener.ThatSwallows();
        var quick = new McpServerLimits { ConnectTimeout = TimeSpan.FromMilliseconds(200) };

        await AssertNeverReachedAsync(hole.Address, nameof(TimeoutException), quick);
    }

    /// <summary>A server that was used and then went off: the call itself finds nobody, on an open client.</summary>
    [Test]
    public async Task AServerThatWentOff_DidNotRunIt()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();

        // No connection is kept, so the call needs a new one, and can't find the old one half closed.
        server.StepsIn = (context, next) =>
        {
            context.Response.Headers.Connection = "close";
            return next(context);
        };
        await connection.ListAsync(CancellationToken.None);
        await server.StopAsync();

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        Assert.Multiple(() =>
        {
            Assert.That(end.ForADeveloper, Does.Contain($"{server.Address.Port}"));
            Assert.That(server.CountOf(RequestMethods.ToolsCall), Is.Zero);
        });
    }

    /// <summary>A call to this address is told as not run, and the log has the failure with this in it.</summary>
    private static async Task AssertNeverReachedAsync(Uri address, string raw, McpServerLimits? limits = null)
    {
        await using var connection = new ServerConnection("gate", address, [], null, limits ?? new McpServerLimits(),
            new FakeTimeProvider());

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        Assert.That(end.ForADeveloper, Does.Contain("gate_turn").And.Contain(raw));
    }
}
