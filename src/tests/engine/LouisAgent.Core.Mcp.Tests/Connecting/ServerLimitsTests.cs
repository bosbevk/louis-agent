using System.IO.Compression;
using System.Text;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting;

/// <summary>
/// A server takes no more time and no more room than the limits give it, whatever it sends and however it sends it,
/// and what the connection says of it never holds its address.
/// </summary>
public class ServerLimitsTests
{
    /// <summary>The limits of a test: the defaults, with a reply small enough to pass in one test.</summary>
    private static readonly McpServerLimits Limits = new() { ReplyBytes = 8192 };

    private MadeUpServer _server = null!;
    private FakeTimeProvider _clock = null!;

    /// <summary>Starts a server, and a clock that moves only when the test says so.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _server = await MadeUpServer.StartAsync();
        _clock = new FakeTimeProvider();
    }

    /// <summary>Stops it.</summary>
    [TearDown]
    public async Task StopTheServer() => await _server.DisposeAsync();

    /// <summary>A server that takes the connection and never answers fails when the list's time is up.</summary>
    [Test]
    public async Task AServerThatNeverAnswers_Fails_WithinTheListLimit()
    {
        var silent = new HeldRequests(_ => true);
        _server.StepsIn = silent.StepInAsync;
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Task<IReadOnlyList<Tool>> list = connection.ListAsync(CancellationToken.None);
        await silent.Came;
        _clock.Advance(Limits.ListTimeout - TimeSpan.FromSeconds(1));
        bool endedEarly = list.IsCompleted;
        _clock.Advance(TimeSpan.FromSeconds(1));

        Exception failure = await FailureOfAsync(list);
        Assert.Multiple(() =>
        {
            Assert.That(endedEarly, Is.False);
            AssertSaysItsName<TimeoutException>(failure, "within 00:00:10");
        });
    }

    /// <summary>A server that is slow with its first answer is waited for, and not asked again another way.</summary>
    [Test]
    public async Task ASlowFirstAnswer_IsWaitedFor_AndAskedOnce()
    {
        var slow = HeldRequests.Asking(RequestMethods.ServerDiscover);
        _server.StepsIn = slow.StepInAsync;
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Task<IReadOnlyList<Tool>> list = connection.ListAsync(CancellationToken.None);
        await slow.Came;
        _clock.Advance(Limits.ListTimeout - TimeSpan.FromSeconds(1));
        slow.LetGo();
        IReadOnlyList<Tool> tools = await list.WaitAsync(HeldRequests.Patience);

        Assert.Multiple(() =>
        {
            Assert.That(tools, Has.Count.EqualTo(1));
            Assert.That(_server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1));
            Assert.That(_server.CountOf(RequestMethods.Initialize), Is.Zero, "the older greeting isn't tried");
        });
    }

    /// <summary>A server that goes quiet in the middle of its answer fails when the list's time is up.</summary>
    [TestCase("application/json")]
    [TestCase("text/event-stream")]
    public async Task AServerThatGoesQuietMidway_Fails_WithinTheListLimit(string kind)
    {
        var quiet = new TaskCompletionSource();
        _server.StepsIn = async (context, _) =>
        {
            context.Response.ContentType = kind;
            await context.Response.WriteAsync("data: {\"jsonrpc\"");
            await context.Response.Body.FlushAsync();
            quiet.TrySetResult();
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        };
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Task<IReadOnlyList<Tool>> list = connection.ListAsync(CancellationToken.None);
        await quiet.Task.WaitAsync(HeldRequests.Patience);
        _clock.Advance(Limits.ListTimeout);

        AssertSaysItsName<TimeoutException>(await FailureOfAsync(list), "within 00:00:10");
    }

    /// <summary>The limit is the whole list's: pages that are each in time still run out of it together.</summary>
    [Test]
    public async Task TheListLimit_CoversEveryPage()
    {
        _server.Lists = _ =>
        {
            _clock.Advance(Limits.ListTimeout * 0.4);
            return MadeUpServer.Page(["look"], "more");
        };
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Exception failure = await FailureOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            AssertSaysItsName<TimeoutException>(failure, "within 00:00:10");
            Assert.That(_server.CountOf(RequestMethods.ToolsList), Is.EqualTo(3));
        });
    }

    /// <summary>A server that always has a next page is stopped long before the time is up.</summary>
    [Test]
    public async Task AListThatNeverEnds_IsStopped()
    {
        _server.Lists = _ => MadeUpServer.Page(["look"], "more");
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Exception failure = await FailureOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            AssertSaysItsName<InvalidDataException>(failure, "32 pages");
            Assert.That(_server.CountOf(RequestMethods.ToolsList), Is.EqualTo(32));
        });
    }

    /// <summary>The server's own list, larger than a reply may be, fails and names the cap.</summary>
    [Test]
    public async Task AListPastTheCap_Fails()
    {
        var talker = new Tool
        {
            Name = "look",
            Description = new string('a', (int)Limits.ReplyBytes),
        };
        _server.Lists = _ => new ListToolsResult { Tools = [talker] };
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Exception failure = await FailureOfAsync(connection.ListAsync(CancellationToken.None));

        AssertSaysItsName<InvalidDataException>(failure, "8192 bytes");
    }

    /// <summary>A reply that never ends is stopped at the cap, in either of the ways a server may answer.</summary>
    [TestCase("application/json")]
    [TestCase("text/event-stream")]
    public async Task AReplyThatNeverEnds_IsStoppedAtTheCap(string kind)
    {
        // Small events with an id: one after another they pass the cap, and the id invites the client to ask for more.
        byte[] piece = Encoding.UTF8.GetBytes("id: 1\ndata:\n\n");
        _server.StepsIn = async (context, _) =>
        {
            context.Response.ContentType = kind;
            while (!context.RequestAborted.IsCancellationRequested) await context.Response.Body.WriteAsync(piece);
        };
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Exception failure = await FailureOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            AssertSaysItsName<InvalidDataException>(failure, "8192 bytes");
            Assert.That(_server.Requests, Has.Count.EqualTo(1), "nothing more is asked");
        });
    }

    /// <summary>Compression is never asked for, and a reply that comes compressed anyway is not opened.</summary>
    [Test]
    public async Task ACompressedReply_IsNotOpened()
    {
        string? asksFor = null;
        _server.StepsIn = async (context, next) =>
        {
            asksFor ??= context.Request.Headers.AcceptEncoding.ToString();
            Stream wire = context.Response.Body;
            await using var squeezed = new GZipStream(wire, CompressionLevel.Optimal, leaveOpen: true);
            context.Response.Headers.ContentEncoding = "gzip";
            context.Response.Body = squeezed;
            await next(context);
            await squeezed.FlushAsync();
            context.Response.Body = wire;
        };
        await using ServerConnection connection = _server.Connect(Limits, _clock);

        Exception failure = await FailureOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(asksFor, Is.Empty, "no compression is asked for");
            Assert.That(failure, Is.Not.InstanceOf<AssertionException>(), "the list never opened");
        });
    }

    /// <summary>What the list failed with; a list that came back, or never ended, is what fails the test.</summary>
    private static async Task<Exception> FailureOfAsync(Task<IReadOnlyList<Tool>> list)
    {
        try
        {
            IReadOnlyList<Tool> tools = await list.WaitAsync(HeldRequests.Patience);
            return new AssertionException($"it came back with {tools.Count} tools");
        }
        catch (Exception failure)
        {
            return list.IsCompleted ? failure : new AssertionException("it never ended", failure);
        }
    }

    /// <summary>The failure is of this kind, names the server and the limit, and holds no address.</summary>
    private void AssertSaysItsName<TFailure>(Exception failure, string limit)
    {
        Assert.That(failure, Is.InstanceOf<TFailure>());
        Assert.That(failure.Message, Does.Contain("gate").And.Contain(limit));
        Assert.That(failure.Message, Does.Not.Contain(_server.Address.Host).And.Not.Contain($"{_server.Address.Port}"));
    }
}
