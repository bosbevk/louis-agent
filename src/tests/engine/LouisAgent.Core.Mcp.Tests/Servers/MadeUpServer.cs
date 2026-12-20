using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Servers;

/// <summary>
/// A small real MCP server on a free loopback port. A test changes what it lists, steps in before it answers, stops it
/// and starts it again on the same port, and counts what reached it.
/// </summary>
/// <remarks>
/// A Fake (Meszaros's test doubles): the SDK's own server over real sockets, so a proof runs the connection's code to
/// the wire and back, with nothing to install.
/// </remarks>
internal sealed class MadeUpServer : IAsyncDisposable
{
    /// <summary>The path the server answers on.</summary>
    private const string Path = "/mcp";

    /// <summary>The header in which an SDK client names what a message asks for.</summary>
    private const string AsksHeader = "Mcp-Method";

    private readonly HttpServerSessionMode _sessions;

    /// <summary>Guards the requests and the calls, which the server adds to while a test reads them.</summary>
    private readonly Lock _lock = new();

    private readonly List<ServerRequest> _requests = [];
    private readonly List<CallToolRequestParams> _calls = [];
    private WebApplication? _running;
    private int _port;
    private X509Certificate2? _certificate;

    private MadeUpServer(HttpServerSessionMode sessions) => _sessions = sessions;

    /// <summary>
    /// The address it answers on, the same after it was stopped and started again: https when it was given a
    /// certificate to serve, and plain http when not.
    /// </summary>
    public Uri Address =>
        new($"{(_certificate is null ? Uri.UriSchemeHttp : Uri.UriSchemeHttps)}://{IPAddress.Loopback}:{_port}{Path}");

    /// <summary>What it lists, asked for each page: one tool called <c>look</c> until a test changes it.</summary>
    public Func<ListToolsRequestParams?, ListToolsResult> Lists { get; set; } = _ => Page("look");

    /// <summary>What it answers a call with: the text <c>seen</c> until a test changes it.</summary>
    public Func<CallToolRequestParams, CancellationToken, Task<CallToolResult>> Answers { get; set; } =
        (_, _) => Task.FromResult(Says("seen"));

    /// <summary>
    /// What it answers a read with: a text that says <c>seen</c>, at any address, until a test changes it.
    /// </summary>
    public Func<ReadResourceRequestParams, CancellationToken, Task<ReadResourceResult>> Reads { get; set; } =
        (read, _) => Task.FromResult(MadeUpResources.Text(read.Uri, "seen"));

    /// <summary>The version it gives itself from its next start on.</summary>
    public string Version { get; set; } = "1.0";

    /// <summary>Every call its tools got, in order, as it was sent.</summary>
    public IReadOnlyList<CallToolRequestParams> Calls
    {
        get
        {
            lock (_lock) return [.. _calls];
        }
    }

    /// <summary>Steps in before the server answers: it answers itself, waits, or lets the request through.</summary>
    public Func<HttpContext, RequestDelegate, Task>? StepsIn { get; set; }

    /// <summary>Every request that reached it, in order, its earlier runs' too.</summary>
    public IReadOnlyList<ServerRequest> Requests
    {
        get
        {
            lock (_lock) return [.. _requests];
        }
    }

    /// <summary>Starts a server on a free port, with no sessions unless the test wants them.</summary>
    public static async Task<MadeUpServer> StartAsync(HttpServerSessionMode sessions = HttpServerSessionMode.Stateless,
        X509Certificate2? certificate = null)
    {
        var server = new MadeUpServer(sessions);
        await server.StartAgainAsync(certificate);
        return server;
    }

    /// <summary>One page of a list: a tool for each name, and the mark of the next page if there is one.</summary>
    public static ListToolsResult Page(string[] names, string? next) => new()
    {
        Tools = [.. names.Select(name => new Tool { Name = name })],
        NextCursor = next,
    };

    /// <summary>A whole list, on one page.</summary>
    public static ListToolsResult Page(params string[] names) => Page(names, next: null);

    /// <summary>An answer to a call: a block of text for each of these.</summary>
    public static CallToolResult Says(params string[] texts) => new()
    {
        Content = [.. texts.Select(text => new TextContentBlock { Text = text })],
    };

    /// <summary>
    /// Turns every request away, as a server whose tools are down behind it does. It answers at once, where a stopped
    /// one is waited for.
    /// </summary>
    public static Task TurnAway(HttpContext context, RequestDelegate next)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return Task.CompletedTask;
    }

    /// <summary>What a person sets for it once they accept every tool on the list it gives now.</summary>
    public McpServerOptions Accept()
    {
        IList<Tool> listed = Lists(null).Tools;
        List<string> named = [.. listed.Select(tool => tool.Name)];
        return new McpServerOptions
        {
            Address = Address.AbsoluteUri,
            Tools = named,
            Hash = ServerToolsHash.Of(listed, named).Value,
        };
    }

    /// <summary>What a request asks for over MCP, as <c>tools/list</c>, or nothing when it is no message.</summary>
    public static string? AsksOf(HttpContext context) => context.Request.Headers[AsksHeader];

    /// <summary>
    /// Writes this result as it stands, under the request's own id, for what the SDK's server wouldn't say.
    /// </summary>
    public static async Task WriteResultAsync(HttpContext context, string result)
    {
        using JsonDocument asked = await JsonDocument.ParseAsync(context.Request.Body);
        string id = asked.RootElement.GetProperty("id").GetRawText();
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync($$"""{"jsonrpc":"2.0","id":{{id}},"result":{{result}}}""");
    }

    /// <summary>How many requests asked for this over MCP, as <c>tools/list</c>.</summary>
    public int CountOf(string asks) => Requests.Count(request => request.Asks == asks);

    /// <summary>How many requests came with this HTTP verb.</summary>
    public int CountOf(HttpMethod verb) => Requests.Count(request => request.Verb == verb.Method);

    /// <summary>
    /// A connection to it, under the name <c>gate</c>, on the limits, the clock, the pins and the source of tokens the
    /// test gives.
    /// </summary>
    public ServerConnection Connect(McpServerLimits? limits = null, TimeProvider? clock = null,
        IReadOnlyList<CertificatePin>? pins = null, IServerTokens? tokens = null) =>
        new("gate", Address, pins ?? [], tokens, limits ?? new McpServerLimits(), clock ?? TimeProvider.System);

    /// <summary>
    /// Starts it on its port, or on a free one the first time, with none of its old sessions. The certificate it is
    /// given is the one it serves from now on, and with none given it keeps the one it had; the test owns it.
    /// </summary>
    public async Task StartAgainAsync(X509Certificate2? certificate = null)
    {
        _certificate = certificate ?? _certificate;
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, _port, listen =>
        {
            if (_certificate is { } serving) listen.UseHttps(serving);
        }));
        var itself = new Implementation
        {
            Name = "made-up",
            Version = Version,
        };
        builder.Services.AddMcpServer(server => server.ServerInfo = itself)
            .WithHttpTransport(http => http.SessionMode = _sessions)
            .WithListToolsHandler((request, _) => ValueTask.FromResult(Lists(request.Params)))
            .WithCallToolHandler(async (request, stop) => await AnswerAsync(request.Params!, stop))
            .WithReadResourceHandler(async (request, stop) => await Reads(request.Params!, stop));

        WebApplication app = builder.Build();
        app.Use(CountAndStepInAsync);
        app.MapMcp(Path);
        await app.StartAsync();

        _running = app;
        _port = new Uri(app.Urls.Single()).Port;
    }

    /// <summary>Stops it at once, as a pulled plug does: what it was still answering is cut off.</summary>
    public async Task StopAsync()
    {
        if (_running is not { } app) return;

        _running = null;
        await app.StopAsync(new CancellationToken(canceled: true));
        await app.DisposeAsync();
    }

    /// <summary>Stops it for good.</summary>
    public async ValueTask DisposeAsync() => await StopAsync();

    /// <summary>Counts a request, then gives the test its turn before the server's.</summary>
    private async Task CountAndStepInAsync(HttpContext context, RequestDelegate next)
    {
        Count(new ServerRequest(context.Request.Method, AsksOf(context), context.Request.Headers.Authorization));
        await (StepsIn is { } stepIn ? stepIn(context, next) : next(context));
    }

    /// <summary>Keeps a call, then answers it as the test wants.</summary>
    private Task<CallToolResult> AnswerAsync(CallToolRequestParams call, CancellationToken stop)
    {
        lock (_lock) _calls.Add(call);
        return Answers(call, stop);
    }

    /// <summary>Keeps a request that came in.</summary>
    private void Count(ServerRequest request)
    {
        lock (_lock) _requests.Add(request);
    }
}
