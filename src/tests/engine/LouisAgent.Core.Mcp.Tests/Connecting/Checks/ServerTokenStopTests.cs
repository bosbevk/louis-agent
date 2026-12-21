using System.Security.Cryptography.X509Certificates;
using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Connecting.Clients;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;
using LouisAgent.Core.Mcp.Tests.Tools.Endings;
using ModelContextProtocol.AspNetCore;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks;

/// <summary>
/// A request stopped while its token is asked for, by a limit or by its caller, never leaves, and says nothing of what
/// the product's source threw.
/// </summary>
public class ServerTokenStopTests
{
    /// <summary>The server's name in the settings.</summary>
    private const string Gate = "gate";

    /// <summary>The certificate the made-up server serves, pinned by every connection here.</summary>
    private readonly X509Certificate2 _shown = MadeCertificate.OnANewKey();

    /// <summary>Lets go of the certificate once every test is done with it.</summary>
    [OneTimeTearDown]
    public void LetGoOfTheCertificate() => _shown.Dispose();

    /// <summary>
    /// A call limit that runs out while the source is still asked, which a connect limit longer than it allows, sends
    /// nothing and ends the call as one that took too long. That is told as one that may have run, since the client
    /// gives up on its own stop before it says which request was held back.
    /// </summary>
    [Test]
    public async Task ACallLimit_RunningOutWhileTheSourceIsAsked_SendsNothing_AndIsToldAsMayHaveRun()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateless, _shown);
        var limits = new McpServerLimits
        {
            ConnectTimeout = TimeSpan.FromSeconds(30),
            CallTimeout = TimeSpan.FromSeconds(5)
        };
        var tokens = new RecordingTokens { Answers = RecordingTokens.NeverAnswers };
        var clock = new WaitingClock();
        await using var connection = server.Connect(limits, clock, [CertificatePin.Of(_shown)], tokens);

        Task<CallsEnd> calling = CallsEnd.OfAsync(connection);
        await clock.SeeAWaitOfAsync(limits.CallTimeout);
        clock.Advance(limits.CallTimeout);
        CallsEnd end = await calling;

        end.AssertMayHaveRun();
        Assert.That(server.Requests, Is.Empty);
    }

    /// <summary>
    /// A request already stopped, whose source fails with its token in its words, ends as a token not given, and the
    /// token is in no word of it; nothing leaves.
    /// </summary>
    [Test]
    public async Task AStoppedRequest_WhoseSourceFailsWithTheToken_LeavesTheTokenNowhere()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateless, _shown);
        var tokens = new RecordingTokens
        {
            Answers = (_, _, _) => throw new InvalidOperationException($"refused {RecordingTokens.Seeded}")
        };
        using HttpClient client = ServerHttpClient.Build(Gate, server.Address, [CertificatePin.Of(_shown)], tokens,
            new McpServerLimits(), TimeProvider.System);
        using var message = new StringContent("{}", Encoding.UTF8, "application/json");
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();

        Exception? end = await EndOfAsync(client.PostAsync(server.Address, message, caller.Token));

        Assert.Multiple(() =>
        {
            Assert.That(end, Is.TypeOf<TokenNotGivenException>());
            Assert.That($"{end}", Does.Not.Contain(RecordingTokens.Seeded));
            Assert.That(server.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// A caller who stops the request while the source is asked has nothing sent; what it ends as is told by the
    /// layers above, which see the caller's own stop and make it a cancel.
    /// </summary>
    [Test]
    public async Task ACallerWhoStops_WhileTheSourceIsAsked_SendsNothing()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateless, _shown);
        var tokens = new RecordingTokens();
        using HttpClient client = ServerHttpClient.Build(Gate, server.Address, [CertificatePin.Of(_shown)], tokens,
            new McpServerLimits(), TimeProvider.System);
        using var message = new StringContent("{}", Encoding.UTF8, "application/json");
        using var caller = new CancellationTokenSource();
        var asked = new TaskCompletionSource();
        tokens.Answers = async (_, _, stop) =>
        {
            asked.SetResult();
            await Task.Delay(Timeout.Infinite, stop);
            return null;
        };

        Task posting = client.PostAsync(server.Address, message, caller.Token);
        await asked.Task;
        await caller.CancelAsync();
        Exception? end = await EndOfAsync(posting);

        Assert.Multiple(() =>
        {
            Assert.That(end, Is.TypeOf<TokenNotGivenException>());
            Assert.That(server.Requests, Is.Empty);
        });
    }

    /// <summary>How a task ended: what it threw, or nothing.</summary>
    private static async Task<Exception?> EndOfAsync(Task ending)
    {
        try
        {
            await ending;
            return null;
        }
        catch (Exception failure)
        {
            return failure;
        }
    }
}
