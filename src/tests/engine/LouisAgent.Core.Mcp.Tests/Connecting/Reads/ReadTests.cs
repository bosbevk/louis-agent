using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Reads;

/// <summary>
/// A read goes over the connection a call uses and leaves it once: within the call's limit and the reply's cap, never
/// while the server's list is refused, stopped at the server when its caller stops it, and with each way it can end
/// told as itself.
/// </summary>
public class ReadTests
{
    /// <summary>The limits of a test that moves its own clock or caps a reply.</summary>
    private static readonly McpServerLimits Limits = new() { ReplyBytes = 8192 };

    /// <summary>A read reaches the server once, at the address asked, and its text comes back whole.</summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task ARead_ReachesTheServerOnce_AndItsTextComesBack(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        string? asked = null;
        server.Reads = (read, _) =>
        {
            asked = read.Uri;
            return Task.FromResult(MadeUpResources.Text(read.Uri, "The gate is open."));
        };

        ReadResourceResult answer = await ReadAsync(connection);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(MadeUpResources.Address));
            Assert.That(server.CountOf(RequestMethods.ResourcesRead), Is.EqualTo(1));
            Assert.That(answer.Contents.OfType<TextResourceContents>().Select(text => text.Text),
                Is.EqualTo(new[] { "The gate is open." }));
        });
    }

    /// <summary>A picture comes back as its own bytes, of the kind the server named.</summary>
    [Test]
    public async Task APicture_ComesBackAsItsBytes()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        server.Reads = (read, _) => Task.FromResult(MadeUpResources.Jpeg(read.Uri));

        ReadResourceResult answer = await ReadAsync(connection);

        BlobResourceContents[] blobs = [.. answer.Contents.OfType<BlobResourceContents>()];
        Assert.Multiple(() =>
        {
            Assert.That(blobs.Select(blob => blob.DecodedData.ToArray()),
                Is.EqualTo(new[] { MadeUpResources.JpegBytes.ToArray() }));
            Assert.That(blobs.Select(blob => blob.MimeType), Is.EqualTo(new[] { "image/jpeg" }));
        });
    }

    /// <summary>
    /// A server that asks for another round of a read gets none, on the newer protocol and on the older one: the read
    /// reached it once, and the caller is told which server asked.
    /// </summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task AReadThatAsksForAnotherRound_GetsNone(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        server.StepsIn = MadeUpResources.AskForAnotherRound;

        Exception? end = await EndOfAsync(ReadAsync(connection));

        Assert.Multiple(() =>
        {
            Assert.That(server.CountOf(RequestMethods.ResourcesRead), Is.EqualTo(1));
            Assert.That(end, Is.InstanceOf<NotSupportedException>().With.Message.Contains("gate"));
        });
    }

    /// <summary>A picture larger than a reply may be fails as too large, naming the cap, and never as not found.</summary>
    [Test]
    public async Task AReadPastTheCap_FailsAsTooLarge()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect(Limits);
        server.Reads = (read, _) => Task.FromResult(MadeUpResources.JpegOver(read.Uri, Limits.ReplyBytes));

        Exception? end = await EndOfAsync(ReadAsync(connection));

        Assert.That(end, Is.InstanceOf<InvalidDataException>().With.Message.Contains("gate")
            .And.Message.Contains("8192 bytes"));
    }

    /// <summary>A server that is off is never reached, so the read surely did nothing there.</summary>
    [Test]
    public async Task AServerThatIsOff_IsNotReached()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        await server.StopAsync();

        Exception? end = await EndOfAsync(ReadAsync(connection));

        Assert.That(end, Is.InstanceOf<ServerNotReachedException>());
    }

    /// <summary>
    /// A read after the server's list was refused sends nothing: not before a client is opened, and not on a client
    /// that was open already.
    /// </summary>
    [Test]
    public async Task AReadAfterTheListWasRefused_SendsNothing()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        var acceptance = new RefusesWhenTold { IsRefused = true };

        Exception? beforeAClient = await EndOfAsync(ReadAsync(connection, acceptance));
        int requestsBefore = server.Requests.Count;
        acceptance.IsRefused = false;
        await connection.ListAsync(acceptance, CancellationToken.None);
        acceptance.IsRefused = true;
        Exception? onAnOpenClient = await EndOfAsync(ReadAsync(connection, acceptance));

        Assert.Multiple(() =>
        {
            Assert.That(beforeAClient, Is.TypeOf<ToolsNotAcceptedException>());
            Assert.That(requestsBefore, Is.Zero, "nothing reached the server");
            Assert.That(onAnOpenClient, Is.TypeOf<ToolsNotAcceptedException>());
            Assert.That(server.CountOf(RequestMethods.ResourcesRead), Is.Zero);
        });
    }

    /// <summary>A caller that stops a read is stopped at once, and the server's read is stopped too.</summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task ACallersStop_ReachesTheServer_AndStaysAStop(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        var came = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.Reads = async (read, stop) =>
        {
            came.TrySetResult();
            // An endless wait ends only by the stop, so the stop is noted as the wait ends.
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, stop);
            }
            finally
            {
                stopped.TrySetResult();
            }

            return MadeUpResources.Text(read.Uri, "never");
        };
        using var caller = new CancellationTokenSource();

        Task<ReadResourceResult> reading = connection.ReadAsync(MadeUpResources.Address, new AcceptsEveryList(),
            caller.Token);
        await came.Task.WaitAsync(HeldRequests.Patience);
        await caller.CancelAsync();
        Exception? told = await EndOfAsync(reading);
        Exception? atTheServer = await EndOfAsync(stopped.Task);

        Assert.Multiple(() =>
        {
            Assert.That(told, Is.InstanceOf<OperationCanceledException>());
            Assert.That(atTheServer, Is.Null, "the server's read was stopped too");
        });
    }

    /// <summary>A read has the call's limit, the opening of the connection included, and is no stop of the caller's.</summary>
    [TestCase(RequestMethods.ServerDiscover)]
    [TestCase(RequestMethods.ResourcesRead)]
    public async Task AReadPastItsLimit_Fails(string asks)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        var clock = new FakeTimeProvider();
        await using ServerConnection connection = server.Connect(Limits, clock);
        var held = HeldRequests.Asking(asks);
        server.StepsIn = held.StepInAsync;

        Task<ReadResourceResult> reading = ReadAsync(connection);
        await held.Came;
        clock.Advance(Limits.CallTimeout - TimeSpan.FromSeconds(1));
        bool endedEarly = reading.IsCompleted;
        clock.Advance(TimeSpan.FromSeconds(1));
        Exception? end = await EndOfAsync(reading);

        Assert.Multiple(() =>
        {
            Assert.That(endedEarly, Is.False);
            Assert.That(end, Is.InstanceOf<TimeoutException>().With.Message.Contains("gate"));
        });
    }

    /// <summary>
    /// A server that has nothing at the address says so in the newer protocol's code or the older one's, and either is
    /// told as nothing there, on both protocols; any other error is not.
    /// </summary>
    [TestCase(McpErrorCode.InvalidParams, HttpServerSessionMode.Stateless, true)]
    [TestCase(McpErrorCode.ResourceNotFound, HttpServerSessionMode.Stateless, true)]
    [TestCase(McpErrorCode.InvalidParams, HttpServerSessionMode.Stateful, true)]
    [TestCase(McpErrorCode.ResourceNotFound, HttpServerSessionMode.Stateful, true)]
    [TestCase(McpErrorCode.InternalError, HttpServerSessionMode.Stateless, false)]
    public async Task NothingThere_IsToldAsItself(McpErrorCode code, HttpServerSessionMode sessions, bool isNotFound)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        server.Reads = MadeUpResources.NothingThere(code);

        Exception? end = await EndOfAsync(ReadAsync(connection));

        Assert.Multiple(() =>
        {
            Assert.That(end is ResourceNotFoundException, Is.EqualTo(isNotFound), $"{end}");
            Assert.That(end, Is.Not.Null.And.Not.InstanceOf<ServerNotReachedException>()
                .And.Not.InstanceOf<AssertionException>());
            Assert.That(server.CountOf(RequestMethods.ResourcesRead), Is.EqualTo(1));
        });
    }

    /// <summary>A server that went off and came back answers the next read, over the same connection.</summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task AServerThatIsBack_AnswersTheNextRead(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        await ReadAsync(connection);

        await server.StopAsync();
        Exception? whileOff = await EndOfAsync(ReadAsync(connection));
        await server.StartAgainAsync();
        Exception? after = await EndOfAsync(ReadAsync(connection));

        Assert.Multiple(() =>
        {
            Assert.That(whileOff, Is.InstanceOf<ServerNotReachedException>());
            Assert.That(after, Is.Null);
            Assert.That(server.CountOf(RequestMethods.ResourcesRead), Is.EqualTo(2), "the failed one was never sent");
        });
    }

    /// <summary>A read of the test's address, under this acceptance or one that refuses nothing.</summary>
    private static Task<ReadResourceResult> ReadAsync(ServerConnection connection,
        IToolsAcceptance? acceptance = null) =>
        connection.ReadAsync(MadeUpResources.Address, acceptance ?? new AcceptsEveryList(), CancellationToken.None);

    /// <summary>What a task ended with: nothing when it went well, the test's own failure when it never did.</summary>
    private static async Task<Exception?> EndOfAsync(Task task)
    {
        Task first = await Task.WhenAny(task, Task.Delay(HeldRequests.Patience));
        if (first != task) return new AssertionException("it never ended");

        try
        {
            await task;
            return null;
        }
        catch (Exception thrown)
        {
            return thrown;
        }
    }
}
