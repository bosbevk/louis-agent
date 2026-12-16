using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Hosting;

/// <summary>
/// Over HTTP a web page on another site can't have the MCP server run a tool, with the server's key on or off. A
/// caller that isn't a web page, and a page served from this machine, still can.
/// </summary>
public class ForeignOriginTests
{
    /// <summary>The key the server takes where its key check is on.</summary>
    private const string McpKey = "mcp-key-for-the-origin";

    /// <summary>The name of the one tool the test adds to the host: it counts its runs.</summary>
    private const string ToolName = "count_the_run";

    /// <summary>The words that tell this refusal from any other.</summary>
    private const string Reason = "no calls from a web page on another site";

    /// <summary>The call of the counting tool, as an MCP client posts it.</summary>
    private const string ToolCall =
        $$$"""{"jsonrpc":"2.0","method":"tools/call","params":{"name":"{{{ToolName}}}","arguments":{}},"id":1}""";

    /// <summary>How long the server may take to answer, so one that never does fails the test.</summary>
    private static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(30);

    /// <summary>A server whose key check is off on purpose.</summary>
    private static readonly (string Key, string Value)[] Open = [("Mcp:Auth", "off")];

    /// <summary>A server that takes the test's key.</summary>
    private static readonly (string Key, string Value)[] Keyed = [("Mcp:ApiKey", McpKey)];

    private int _toolRuns;

    /// <summary>Starts each case with a tool that has not run.</summary>
    [SetUp]
    public void ForgetTheRuns() => _toolRuns = 0;

    /// <summary>
    /// With the key check off, an <c>Origin</c> that isn't a web address of this machine is refused: another site's,
    /// one that only starts like this machine's, a name a network could give to another machine, one that isn't http,
    /// an empty one, or more than one.
    /// </summary>
    [TestCase("http://evil.example")]
    [TestCase("http://loopback")]
    [TestCase("http://loopback:8000")]
    [TestCase("null")]
    [TestCase("http://localhost.evil.example")]
    [TestCase("http://127.0.0.1.evil.example")]
    [TestCase("file:///c:/page.html")]
    [TestCase("vscode-webview://abc")]
    [TestCase("")]
    [TestCase("http://localhost:6274", "http://evil.example")]
    [TestCase("http://localhost:6274", "http://localhost:6274")]
    public async Task AForeignOrigin_IsRefused_AndNoToolRuns(params string[] origins) =>
        AssertRefused(await SendAsync(Open, new Call(origins)));

    /// <summary>
    /// A site that points its own name at this machine sends that name as its <c>Host</c> too, and is refused.
    /// </summary>
    [Test]
    public async Task AForeignOrigin_WithTheSameHost_IsRefused()
    {
        var call = new Call("http://evil.example") { Host = "evil.example" };

        AssertRefused(await SendAsync(Open, call));
    }

    /// <summary>The server's key doesn't let another site's page in.</summary>
    [Test]
    public async Task AForeignOrigin_WithTheKey_IsRefused()
    {
        var call = new Call("http://evil.example") { Key = McpKey };

        AssertRefused(await SendAsync(Keyed, call));
    }

    /// <summary>
    /// Another site's page that brings no key is told about its origin, not about the key: the origin comes first.
    /// </summary>
    [Test]
    public async Task AForeignOrigin_WithoutTheKey_IsRefusedForItsOrigin() =>
        AssertRefused(await SendAsync(Keyed, new Call("http://evil.example")));

    /// <summary>A caller that sends no <c>Origin</c>, or one of this machine, gets its tool run.</summary>
    [TestCase]
    [TestCase("http://localhost:6274")]
    [TestCase("http://127.0.0.1:5090")]
    [TestCase("http://[::1]:5090")]
    public async Task NoOrigin_OrOneOfThisMachine_RunsTheTool(params string[] origins) =>
        AssertRan(await SendAsync(Open, new Call(origins)));

    /// <summary>A container calls the server by its service's name, sends no <c>Origin</c>, and is let in.</summary>
    [Test]
    public async Task NoOrigin_WithAnotherHost_RunsTheTool()
    {
        var call = new Call { Host = "mcp-server:8080" };

        AssertRan(await SendAsync(Open, call));
    }

    /// <summary>The refusal is a 403 that says why, and the tool never ran.</summary>
    private void AssertRefused(Answer answer) =>
        Assert.Multiple(() =>
        {
            Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(answer.Body, Does.Contain(Reason));
            Assert.That(_toolRuns, Is.Zero, "the tool ran");
        });

    /// <summary>The call was answered, and the tool ran once.</summary>
    private void AssertRan(Answer answer) =>
        Assert.Multiple(() =>
        {
            Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.OK), answer.Body);
            Assert.That(_toolRuns, Is.EqualTo(1), "the tool's runs");
        });

    /// <summary>Serves the counting tool on a test server with these settings, and sends it the call.</summary>
    private async Task<Answer> SendAsync((string Key, string Value)[] settings, Call call)
    {
        var builder = HttpMcpHost.CreateBuilder(settings);
        builder.WebHost.UseTestServer();
        var countingTool = new McpServerToolCreateOptions { Name = ToolName };
        builder.Services.AddMcpServer().WithTools([McpServerTool.Create(() => ++_toolRuns, countingTool)]);
        Answer? answer = null;

        await builder.RunMcpAsync(async host =>
        {
            await host.StartAsync();
            using var late = new CancellationTokenSource(AnswerLimit);
            // The request is written as the server receives it: the test server's HttpClient drops an empty header.
            var context = await ((WebApplication)host).GetTestServer()
                .SendAsync(sent => call.WriteOn(sent.Request), late.Token);
            using var body = new StreamReader(context.Response.Body);
            answer = new Answer((HttpStatusCode)context.Response.StatusCode, await body.ReadToEndAsync(late.Token));
            await host.StopAsync();
        });

        return answer!;
    }

    /// <summary>A call of the counting tool: the origins it names, one header each, its host and its key.</summary>
    private sealed record Call(params string[] Origins)
    {
        /// <summary>The server's name, as the caller knows it.</summary>
        public string Host { get; init; } = "localhost:5090";

        /// <summary>The key the caller brings, if it has one.</summary>
        public string? Key { get; init; }

        /// <summary>Writes the call as the request an MCP client posts.</summary>
        public void WriteOn(HttpRequest request)
        {
            request.Method = HttpMethods.Post;
            request.Path = "/";
            request.Host = new HostString(Host);
            request.Headers.Accept = "application/json, text/event-stream";
            if (Origins.Length > 0) request.Headers.Origin = Origins;
            if (Key is not null) request.Headers["x-api-key"] = Key;

            byte[] body = Encoding.UTF8.GetBytes(ToolCall);
            request.ContentType = "application/json";
            request.ContentLength = body.Length;
            request.Body = new MemoryStream(body);
        }
    }

    /// <summary>What the server answered: the status and the words.</summary>
    private sealed record Answer(HttpStatusCode Status, string Body);
}
