using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Hosting.Credentials;

/// <summary>
/// A console host and an API host, composed from settings that pin an https server's key and mark it as carrying a
/// token, with a product's source of tokens in their services, reach a tool of that server once with the token. A
/// marked server with no source stops the host at start, and the token is in no log, audit record, exception or word
/// the model reads.
/// </summary>
public class ServersWithCredentialsTests
{
    private const string Key = "api-key-for-the-credentials-tests";
    private const string KeyHeader = "x-api-key";
    private const string Gate = "gate";

    private X509Certificate2 _shown = null!;
    private MadeUpServer _server = null!;

    /// <summary>Starts an https server nobody vouched for, with one tool that reads.</summary>
    [SetUp]
    public async Task StartTheServer()
    {
        _shown = MadeCertificate.OnANewKey();
        _server = await MadeUpServer.StartAsync(certificate: _shown);
        _server.Lists = _ => new ListToolsResult
        {
            Tools =
            [
                new Tool
                {
                    Name = "look",
                    Annotations = new ToolAnnotations { ReadOnlyHint = true }
                }
            ]
        };
    }

    /// <summary>Stops the server.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _server.DisposeAsync();
        _shown.Dispose();
    }

    /// <summary>
    /// A console host reaches a pinned server once, and every request of it carried the token the product gave, which
    /// the audit record says ran.
    /// </summary>
    [Test]
    public async Task AConsoleHost_ReachesAPinnedServerOnce_WithTheToken()
    {
        var tokens = new RecordingTokens();
        var model = new FakeChatClient(Calls("c1", "gate_look"), Says("done"));
        await using ServersHost host = ServersHost.Compose(Servers(), WithTokens(tokens), model);

        await RunAChatAsync(host);

        AssertReachedOnceWithTheToken(tokens, host.Audit.Records);
    }

    /// <summary>The same over the API: a chat's message reaches the pinned server once, with the token.</summary>
    [Test]
    public async Task AnApiHost_ReachesAPinnedServerOnce_WithTheToken()
    {
        var tokens = new RecordingTokens();
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Api:ApiKey"] = Key;
        var model = new FakeChatClient(Calls("c1", "gate_look"), Says("done"));
        ServersHost.HostsParts parts = ServersHost.AddServers(builder, Servers(),
            agent =>
            {
                agent.Api();
                WithTokens(tokens)(agent);
            }, model);
        await using WebApplication app = builder.Build();
        app.UseLouisAgent();
        await app.StartAsync();
        using HttpClient client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(KeyHeader, Key);

        using HttpResponseMessage opened = await client.PostAsJsonAsync("/v1/sessions",
            new CreateSessionRequest(null, null, null, [Gate]), SessionJson.SnakeCase);
        string chat = (await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!.SessionId;
        using HttpResponseMessage sent = await client.PostAsJsonAsync($"/v1/sessions/{chat}/messages",
            new SendMessageRequest("look", null));
        await sent.Content.ReadAsStringAsync();

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        AssertReachedOnceWithTheToken(tokens, parts.Audit.Records);
    }

    /// <summary>
    /// A server marked as carrying a token, with no source in the host's services, stops the host at start.
    /// </summary>
    [Test]
    public async Task AMarkedServerWithNoSource_StopsTheHostAtStart_NamingTheKey()
    {
        await using ServersHost host = ServersHost.Compose(Servers());

        Exception? stopped = Assert.CatchAsync<Exception>(async () => await host.Host.StartAsync());

        Assert.That(stopped?.Message, Does.Contain($"McpServers:Servers:{Gate}:CarriesToken"));
    }

    /// <summary>
    /// A call the server serves and one it refuses for its token: the seeded token is in no log line, Debug included,
    /// no audit record, no exception and nothing the model reads, and neither is the server's address in the model's
    /// words.
    /// </summary>
    [Test]
    public async Task TheSeededToken_IsFoundNowhere_AcrossARunWithARefusal()
    {
        var tokens = new RecordingTokens();
        var model = new FakeChatClient(Calls("c1", "gate_look"), Calls("c2", "gate_look"), Says("done"));
        int calls = 0;
        _server.StepsIn = (context, next) =>
        {
            bool isASecondCall = MadeUpServer.AsksOf(context) == "tools/call" && Interlocked.Increment(ref calls) > 1;
            if (!isASecondCall) return next(context);

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
            return Task.CompletedTask;
        };
        await using ServersHost host = ServersHost.Compose(Servers(), WithTokens(tokens), model);

        List<AIContent> streamed = await RunAChatAsync(host);

        string logged = string.Join('\n', host.Log.LinesFrom(LogLevel.Trace));
        string audited = string.Join('\n', host.Audit.Records.Select(JsonOf));
        string told = ModelWords(model, streamed);
        Assert.Multiple(() =>
        {
            Assert.That(tokens.AsksFor(Gate), Is.GreaterThan(1), "the source was asked for each request");
            Assert.That(tokens.RefusalsOf(Gate), Is.EqualTo(1));
            Assert.That(_server.Calls, Has.Count.EqualTo(1), "the refused call did nothing");
            Assert.That(logged, Does.Contain("401"), "the refusal was logged, so the search had lines to read");
            Assert.That(logged, Does.Not.Contain(RecordingTokens.Seeded));
            Assert.That(audited, Does.Contain("gate_look").And.Not.Contain(RecordingTokens.Seeded));
            Assert.That(told, Does.Not.Contain(RecordingTokens.Seeded));
            Assert.That(told, Does.Not.Contain($"{_server.Address.Port}").And.Not.Contain(_server.Address.Host));
        });
    }

    /// <summary>
    /// A source that fails with the seeded token in its own words has the call end as not run, the server hears
    /// nothing of it, and the token is in no log line at any level, no audit record and nothing the model reads.
    /// </summary>
    [Test]
    public async Task ASourceThatFailsWithTheToken_LeavesItNowhere_AndTheCallDidNotRun()
    {
        var tokens = new RecordingTokens();
        var model = new FakeChatClient(Calls("c1", "gate_look"), Says("done"));
        await using ServersHost host = ServersHost.Compose(Servers(), WithTokens(tokens), model);

        List<AIContent> streamed = await RunAChatAsync(host, () => tokens.Answers = (_, _, _) =>
            throw new InvalidOperationException($"the store holds {RecordingTokens.Seeded}"));

        string logged = string.Join('\n', host.Log.LinesFrom(LogLevel.Trace));
        string audited = string.Join('\n', host.Audit.Records.Select(JsonOf));
        string told = ModelWords(model, streamed);
        Assert.Multiple(() =>
        {
            Assert.That(_server.Calls, Is.Empty, "nothing was sent for the call");
            Assert.That(told, Does.Contain("was NOT run"));
            Assert.That(logged, Does.Contain("gate_look failed"),
                "the failure was logged, so the search had it to read");
            Assert.That(logged, Does.Not.Contain(RecordingTokens.Seeded));
            Assert.That(audited, Does.Not.Contain(RecordingTokens.Seeded));
            Assert.That(told, Does.Not.Contain(RecordingTokens.Seeded));
        });
    }

    /// <summary>
    /// The server is called once, and each request it saw carried a token of the product's, as the audit says.
    /// </summary>
    private void AssertReachedOnceWithTheToken(RecordingTokens tokens, IReadOnlyList<AuditEvent.ToolCall> records)
    {
        var ended = records.Where(record => record.Stage == AuditStage.Ended).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(_server.Calls.Select(call => call.Name), Is.EqualTo(new[] { "look" }));
            Assert.That(_server.Requests, Is.Not.Empty);
            Assert.That(_server.Requests.Select(request => request.Authorization?.ToString()),
                Has.All.StartWith($"Bearer {RecordingTokens.Seeded}-{Gate}-"));
            Assert.That(tokens.AsksFor(Gate), Is.GreaterThan(0));
            Assert.That(ended.Select(record => (record.Tool, record.Outcome)),
                Is.EqualTo(new (string, AuditOutcome?)[] { ("gate_look", AuditOutcome.Ran) }));
        });
    }

    /// <summary>The server in the settings: pinned to its key, trusted, and marked as carrying a token.</summary>
    private Dictionary<string, McpServerOptions> Servers()
    {
        McpServerOptions settings = _server.Accept();
        settings.Trusted = true;
        settings.Pins = [CertificatePin.Of(_shown).Value];
        settings.CarriesToken = true;
        return new Dictionary<string, McpServerOptions> { [Gate] = settings };
    }

    /// <summary>What a product writes beside its servers: its source of tokens in the host's services.</summary>
    private static Action<LouisAgent.Core.Hosting.Builder.LouisAgentBuilder> WithTokens(RecordingTokens tokens) =>
        agent => agent.Services.AddSingleton<IServerTokens>(tokens);

    /// <summary>One chat of one message in a console host, and what the turn streamed.</summary>
    private static async Task<List<AIContent>> RunAChatAsync(ServersHost host, Action? beforeTheChat = null)
    {
        List<AIContent> streamed = [];
        await host.Host.RunAgentAsync(async (AgentHostContext context, CancellationToken stop) =>
        {
            beforeTheChat?.Invoke();
            var chat = context.Engine.StartConversation();
            await foreach (ChatResponseUpdate update in context.Engine.StreamPromptAsync(chat, "look", stop))
                streamed.AddRange(update.Contents);
        });
        return streamed;
    }

    /// <summary>Everything the model was sent and said: its messages, the tools' results and their failures.</summary>
    private static string ModelWords(FakeChatClient model, List<AIContent> streamed)
    {
        IEnumerable<AIContent> sent = model.Requests.SelectMany(request => request.Messages)
            .SelectMany(message => message.Contents);
        return string.Join('\n', sent.Concat(streamed).Select(WordsOf));
    }

    /// <summary>The words one piece of content carries, a result's and an exception's too.</summary>
    private static string WordsOf(AIContent content) => content switch
    {
        FunctionResultContent result => $"{result.Result} {result.Exception}",
        TextContent text => text.Text,
        _ => $"{content}",
    };

    /// <summary>An audit record as the JSON the audit would write it in.</summary>
    private static string JsonOf(AuditEvent.ToolCall record) => JsonSerializer.Serialize(record);

    /// <summary>The model asking for this tool, with no arguments.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Calls(string id, string tool) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent(id, tool, new Dictionary<string, object?>())]));

    /// <summary>The model's next reply: these words.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says(string words) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, words));
}
