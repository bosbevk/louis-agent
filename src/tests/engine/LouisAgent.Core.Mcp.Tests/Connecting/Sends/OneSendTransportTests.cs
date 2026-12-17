using System.Net;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Sends;

/// <summary>
/// A call leaves this process once, whatever comes back: a server that wants another round, one that answers with an
/// error, one that points elsewhere and one that is cut off each count one call, and the caller is told it failed.
/// </summary>
public class OneSendTransportTests
{
    /// <summary>A call that takes no arguments.</summary>
    private static readonly Dictionary<string, object?> Nothing = [];

    /// <summary>
    /// A server that asks for another round gets none, on the newer protocol and on the older one: the caller is told
    /// at once which server asked.
    /// </summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task AServerThatAsksForAnotherRound_GetsNone(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        server.StepsIn = OnACall(context =>
            MadeUpServer.WriteResultAsync(context, """{"resultType":"input_required","requestState":"round 2"}"""));

        Exception? end = await EndOfCallAsync(connection);

        Assert.Multiple(() =>
        {
            Assert.That(server.CountOf(RequestMethods.ToolsCall), Is.EqualTo(1));
            Assert.That(end, Is.InstanceOf<NotSupportedException>().With.Message.Contains("gate"));
        });
    }

    /// <summary>A server that asks for a person's input is a failure and not a wait, and gets no second send.</summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task AServerThatAsksForInput_GetsNone(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        const string asks =
            """
            {"resultType":"input_required","requestState":"round 2","inputRequests":{"pin":{
             "method":"elicitation/create",
             "params":{"message":"Which pin?","requestedSchema":{"type":"object","properties":{}}}}}}
            """;
        server.StepsIn = OnACall(context => MadeUpServer.WriteResultAsync(context, asks));

        Exception? end = await EndOfCallAsync(connection);

        Assert.Multiple(() =>
        {
            Assert.That(server.CountOf(RequestMethods.ToolsCall), Is.EqualTo(1));
            Assert.That(end, Is.Not.Null.And.Not.InstanceOf<OperationCanceledException>()
                .And.Not.InstanceOf<AssertionException>());
        });
    }

    /// <summary>A list that asks for another round gets it: only a call is sent once.</summary>
    [Test]
    public async Task AListThatAsksForAnotherRound_GetsIt()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        bool isFirst = true;
        server.StepsIn = (context, next) =>
        {
            if (MadeUpServer.AsksOf(context) != RequestMethods.ToolsList || !isFirst) return next(context);

            isFirst = false;
            return MadeUpServer.WriteResultAsync(context,
                """{"resultType":"input_required","requestState":"round 2"}""");
        };

        Exception? end = await EndOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(end, Is.Null);
            Assert.That(server.CountOf(RequestMethods.ToolsList), Is.EqualTo(2));
        });
    }

    /// <summary>A status that other clients answer with another try is the end of a call here.</summary>
    [TestCase(HttpStatusCode.TemporaryRedirect)]
    [TestCase(HttpStatusCode.PermanentRedirect)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.RequestTimeout)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task AStatusThatAsksForAnotherTry_GetsNone(HttpStatusCode status)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        server.StepsIn = OnACall(context =>
        {
            context.Response.StatusCode = (int)status;
            context.Response.Headers.Location = server.Address.AbsoluteUri;
            context.Response.Headers.WWWAuthenticate = "Bearer";
            context.Response.Headers.RetryAfter = "0";
            return Task.CompletedTask;
        });

        await AssertItFailedOnceAsync(server, connection);
    }

    /// <summary>
    /// A connection that is cut while the call is on it is the end of the call, though it was open and used before.
    /// </summary>
    [Test]
    public async Task ACallThatIsCutOff_IsNotSentAgain()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        server.StepsIn = OnACall(context =>
        {
            context.Abort();
            return Task.CompletedTask;
        });

        await AssertItFailedOnceAsync(server, connection);
    }

    /// <summary>
    /// An answer that breaks off halfway is asked for by its place in the stream, and the call itself isn't sent again.
    /// </summary>
    [Test]
    public async Task AnAnswerThatBreaksOff_IsAskedFor_WithoutTheCall()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        server.StepsIn = OnACall(context =>
        {
            context.Response.ContentType = "text/event-stream";
            return context.Response.WriteAsync("id: 1\nretry: 10\ndata:\n\n");
        });

        await AssertItFailedOnceAsync(server, connection);
        Assert.That(server.CountOf(HttpMethod.Get), Is.EqualTo(1));
    }

    /// <summary>
    /// A call goes out in the one way .NET never sends twice: over HTTP/1.1, with a body, and without asking first
    /// whether the body may come.
    /// </summary>
    [Test]
    public async Task ACall_GoesOut_InTheWayThatIsNeverRepeated()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        string? sentAs = null;
        server.StepsIn = (context, next) =>
        {
            IHeaderDictionary headers = context.Request.Headers;
            if (MadeUpServer.AsksOf(context) == RequestMethods.ToolsCall)
                sentAs = $"{context.Request.Protocol}, {headers.TransferEncoding}, expects '{headers.Expect}'";
            return next(context);
        };

        await connection.CallAsync("look", Nothing, CancellationToken.None);

        Assert.That(sentAs, Is.EqualTo("HTTP/1.1, chunked, expects ''"));
    }

    /// <summary>
    /// Content of a kind MCP's own client can't read fails the call, so what the server said is never left out unsaid.
    /// </summary>
    [Test]
    public async Task ContentNobodyCanRead_FailsTheCall()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        server.StepsIn = OnACall(context => MadeUpServer.WriteResultAsync(context,
            """{"resultType":"complete","content":[{"type":"text","text":"seen"},{"type":"hologram"}]}"""));

        await AssertItFailedOnceAsync(server, connection);
    }

    /// <summary>A call now fails, with no stop of the caller's, and the server counts one call.</summary>
    private static async Task AssertItFailedOnceAsync(MadeUpServer server, ServerConnection connection)
    {
        Exception? end = await EndOfCallAsync(connection);

        Assert.Multiple(() =>
        {
            Assert.That(server.CountOf(RequestMethods.ToolsCall), Is.EqualTo(1));
            Assert.That(end, Is.Not.Null.And.Not.InstanceOf<OperationCanceledException>());
        });
    }

    /// <summary>What a call now ends with, or nothing when it is answered.</summary>
    private static Task<Exception?> EndOfCallAsync(ServerConnection connection) =>
        EndOfAsync(connection.CallAsync("look", Nothing, CancellationToken.None));

    /// <summary>What an ask ended with: nothing when it went well, the test's own failure when it never did.</summary>
    private static async Task<Exception?> EndOfAsync(Task asked)
    {
        try
        {
            await asked.WaitAsync(HeldRequests.Patience);
            return null;
        }
        catch (TimeoutException)
        {
            return new AssertionException("it never ended");
        }
        catch (Exception thrown)
        {
            return thrown;
        }
    }

    /// <summary>Steps in on a call, and lets every other request through.</summary>
    private static Func<HttpContext, RequestDelegate, Task> OnACall(Func<HttpContext, Task> answer) =>
        (context, next) => MadeUpServer.AsksOf(context) == RequestMethods.ToolsCall ? answer(context) : next(context);
}
