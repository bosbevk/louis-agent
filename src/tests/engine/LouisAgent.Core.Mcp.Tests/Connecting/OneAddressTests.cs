using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Connecting.Clients;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting;

/// <summary>
/// The connection goes to the address it was given and nowhere else: no redirect, no proxy, no older way of talking
/// that lets the server name another address, nothing the server asked to be remembered, and nothing of our trace.
/// </summary>
public class OneAddressTests
{
    /// <summary>The headers .NET sends a trace and what is attached to it in.</summary>
    private static readonly string[] TraceHeaders = ["traceparent", "tracestate", "baggage"];

    private MadeUpServer _server = null!;
    private MadeUpServer _other = null!;

    /// <summary>Starts the server, and another one that should hear nothing.</summary>
    [SetUp]
    public async Task StartBothServers()
    {
        _server = await MadeUpServer.StartAsync();
        _other = await MadeUpServer.StartAsync();
    }

    /// <summary>Stops both.</summary>
    [TearDown]
    public async Task StopBothServers()
    {
        await _server.DisposeAsync();
        await _other.DisposeAsync();
    }

    /// <summary>A redirect is a failure, whichever one it is, and the server it points to hears nothing.</summary>
    [TestCase(StatusCodes.Status302Found)]
    [TestCase(StatusCodes.Status307TemporaryRedirect)]
    [TestCase(StatusCodes.Status308PermanentRedirect)]
    public async Task ARedirect_IsNotFollowed(int status)
    {
        _server.StepsIn = (context, _) =>
        {
            context.Response.StatusCode = status;
            context.Response.Headers.Location = _other.Address.AbsoluteUri;
            return Task.CompletedTask;
        };
        await using ServerConnection connection = _server.Connect();

        Assert.Multiple(() =>
        {
            Assert.That(async () => await connection.ListAsync(CancellationToken.None),
                Throws.InstanceOf<HttpRequestException>());
            Assert.That(_other.Requests, Is.Empty);
        });
    }

    /// <summary>The proxy this machine's environment names is not used.</summary>
    [Test, NonParallelizable]
    public async Task AProxyOfTheEnvironment_IsNotUsed()
    {
        // What .NET reads from the environment or the system is kept here, once for the process.
        IWebProxy environment = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new WebProxy(new Uri(_other.Address.GetLeftPart(UriPartial.Authority)));
        try
        {
            await using ServerConnection connection = _server.Connect();

            await connection.ListAsync(CancellationToken.None);
        }
        finally
        {
            HttpClient.DefaultProxy = environment;
        }

        Assert.Multiple(() =>
        {
            Assert.That(_other.Requests, Is.Empty, "the proxy hears nothing");
            Assert.That(_server.CountOf(RequestMethods.ToolsList), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A server that refuses a message is not tried the older way, in which it names the address to post to.
    /// </summary>
    [Test]
    public async Task ARefusedMessage_IsNotTriedTheOlderWay()
    {
        _server.StepsIn = (context, _) =>
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return Task.CompletedTask;
        };
        await using ServerConnection connection = _server.Connect();

        Assert.Multiple(() =>
        {
            Assert.That(async () => await connection.ListAsync(CancellationToken.None), Throws.Exception);
            Assert.That(_server.CountOf(HttpMethod.Get), Is.Zero);
        });
    }

    /// <summary>A server with sessions gets no request that stands open to hear what it might say later.</summary>
    [Test]
    public async Task NoStream_IsKeptOpen_ForWhatTheServerMightSay()
    {
        await using MadeUpServer stateful = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        await using ServerConnection connection = stateful.Connect();

        for (int ask = 0; ask < 3; ask++) await connection.ListAsync(CancellationToken.None);

        Assert.That(stateful.CountOf(HttpMethod.Get), Is.Zero);
    }

    /// <summary>A cookie the server sets is not sent back.</summary>
    [Test]
    public async Task ACookie_IsNotSentBack()
    {
        List<string> sentBack = [];
        _server.StepsIn = (context, next) =>
        {
            if (context.Request.Headers.Cookie is { Count: > 0 } cookie) sentBack.Add(cookie.ToString());
            context.Response.Headers.SetCookie = "seen=before; Path=/";
            return next(context);
        };
        await using ServerConnection connection = _server.Connect();

        await connection.ListAsync(CancellationToken.None);

        Assert.That(sentBack, Is.Empty);
    }

    /// <summary>
    /// A request carries no id of our trace and nothing attached to it, which may name a customer. It is in our own
    /// trace all the same.
    /// </summary>
    [Test]
    public async Task NoTraceOrBaggage_IsSent_AndTheRequestIsStillASpan()
    {
        ConcurrentQueue<string> sent = [];
        _server.StepsIn = (context, next) =>
        {
            foreach (string header in TraceHeaders.Where(context.Request.Headers.ContainsKey)) sent.Enqueue(header);
            return next(context);
        };
        using var asking = new Activity("asking");
        asking.TraceStateString = "louis=agent";
        asking.AddBaggage("customer", "mallory").Start();
        ConcurrentQueue<Activity> spans = [];
        using ActivityListener listener = ListenUnder(asking.TraceId, spans);
        await using ServerConnection connection = _server.Connect();

        await connection.ListAsync(CancellationToken.None);
        await connection.CallAsync("look", new Dictionary<string, object?>(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_server.Calls, Has.Count.EqualTo(1), "the call came");
            Assert.That(sent.Distinct(), Is.Empty);
            Assert.That(spans, Is.Not.Empty, "each request is a span of ours");
        });
    }

    /// <summary>
    /// Keeps .NET's spans of requests as they end, those of this trace alone. A listener hears the whole process, so
    /// it takes no span of a test that runs beside this one.
    /// </summary>
    private static ActivityListener ListenUnder(ActivityTraceId trace, ConcurrentQueue<Activity> spans)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "System.Net.Http",
            Sample = (ref ActivityCreationOptions<ActivityContext> options) => options.Parent.TraceId == trace
                ? ActivitySamplingResult.AllDataAndRecorded
                : ActivitySamplingResult.None,
            ActivityStopped = span =>
            {
                if (span.TraceId == trace) spans.Enqueue(span);
            },
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    /// <summary>
    /// Only the connect limit ends a connection that is never made: the client has no limit of its own to be mistaken
    /// for it. A connection is made anew now and then, so a name that moved is looked up again.
    /// </summary>
    [Test]
    public void TheConnectLimit_IsTheSockets_AndTheClientHasNone()
    {
        var limits = new McpServerLimits { ConnectTimeout = TimeSpan.FromSeconds(3) };
        using SocketsHttpHandler sockets = ServerHttpClient.BuildSockets(limits, new CertificatePinCheck([]));
        using HttpClient client =
            ServerHttpClient.Build("gate", _server.Address, [], null, limits, TimeProvider.System);

        Assert.Multiple(() =>
        {
            Assert.That(sockets.ConnectTimeout, Is.EqualTo(limits.ConnectTimeout));
            Assert.That(sockets.PooledConnectionLifetime, Is.EqualTo(TimeSpan.FromMinutes(2)));
            Assert.That(client.Timeout, Is.EqualTo(Timeout.InfiniteTimeSpan));
        });
    }
}
