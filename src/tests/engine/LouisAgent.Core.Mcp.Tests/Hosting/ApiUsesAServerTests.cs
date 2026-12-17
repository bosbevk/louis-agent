using System.Net;
using System.Text.Json;
using LouisAgent.Api.Hosting;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Hosting;

/// <summary>
/// The API, composed by the one line a product writes beside its servers, uses a made-up server's tools: a chat saved
/// on it answers 503 while it is silent and opens again once it answers, the toolsets say where it stands, and a tool
/// that acts waits for a yes over HTTP. No answer holds the server's address.
/// </summary>
public class ApiUsesAServerTests
{
    private const string Key = "api-key-for-the-servers-tests";
    private const string KeyHeader = "x-api-key";

    private readonly List<WebApplication> _started = [];
    private MadeUpServer _gate = null!;
    private KeptChats _chats = null!;

    /// <summary>Starts a server whose tools are one that reads and one that acts, and an empty store of chats.</summary>
    [SetUp]
    public async Task StartTheServer()
    {
        _chats = new KeptChats();
        _gate = await MadeUpServer.StartAsync();
        _gate.Lists = _ => new ListToolsResult
        {
            Tools =
            [
                new Tool
                {
                    Name = "look",
                    Annotations = new ToolAnnotations { ReadOnlyHint = true }
                },
                new Tool { Name = "turn" }
            ]
        };
    }

    /// <summary>Stops every host, then the server.</summary>
    [TearDown]
    public async Task StopEverything()
    {
        foreach (WebApplication app in _started) await app.DisposeAsync();

        await _gate.DisposeAsync();
    }

    /// <summary>
    /// A chat saved while its server answered is kept while the server is silent: it answers 503 with the reason and
    /// no address, and the same chat answers once the server does.
    /// </summary>
    [Test]
    public async Task ASavedChat_Answers503WhileItsServerIsSilent_AndOpensOnceItAnswers()
    {
        Running first = await StartAsync(_chats);
        string chat = await OpenChatAsync(first);
        await first.App.DisposeAsync();

        _gate.StepsIn = MadeUpServer.TurnAway;
        Running second = await StartAsync(_chats, Answers("It is shut."));
        (HttpStatusCode status, string body) silent = await SendAsync(second, chat);
        await second.Parts.Clock.SeeAWaitOfAsync(ServersHost.Limits.AskAgainEvery);
        _gate.StepsIn = null;
        second.Parts.Clock.Advance(ServersHost.Limits.AskAgainEvery);
        await second.Parts.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);
        (HttpStatusCode status, string body) answering = await SendAsync(second, chat);

        Assert.Multiple(() =>
        {
            Assert.That(silent.status, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            Assert.That(silent.body, Does.Contain("gate").And.Contain("hasn't answered since this host started"));
            AssertNoAddress(silent.body);
            Assert.That(answering.status, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>
    /// The toolsets say the server is off with its reason while it hasn't answered, available with nothing to add once
    /// it has, and available and silent since a time once it misses a list.
    /// </summary>
    [Test]
    public async Task TheToolsets_SayOff_ThenAvailable_ThenSilentSince()
    {
        _gate.StepsIn = MadeUpServer.TurnAway;
        Running host = await StartAsync(_chats);
        await host.Parts.Clock.SeeAWaitOfAsync(ServersHost.Limits.AskAgainEvery);
        string off = await ToolsetsAsync(host);

        _gate.StepsIn = null;
        host.Parts.Clock.Advance(ServersHost.Limits.AskAgainEvery);
        await host.Parts.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);
        string available = await ToolsetsAsync(host);

        _gate.StepsIn = MadeUpServer.TurnAway;
        host.Parts.Clock.Advance(ServersHost.Limits.ListAgainEvery);
        await host.Parts.Clock.SeeAWaitOfAsync(ServersHost.Limits.AskAgainEvery);
        string silent = await ToolsetsAsync(host);

        Assert.Multiple(() =>
        {
            Assert.That(RowOf(off).GetProperty("available").GetBoolean(), Is.False);
            Assert.That(RowOf(off).GetProperty("reason").GetString(), Does.Contain("hasn't answered since this host"));
            Assert.That(RowOf(available).GetProperty("available").GetBoolean(), Is.True);
            Assert.That(RowOf(available).TryGetProperty("reason", out JsonElement said) && said.ValueKind !=
                JsonValueKind.Null, Is.False);
            Assert.That(RowOf(silent).GetProperty("available").GetBoolean(), Is.True);
            Assert.That(RowOf(silent).GetProperty("reason").GetString(), Does.Contain("hasn't answered since 2026-"));
            AssertNoAddress(off + available + silent);
        });
    }

    /// <summary>
    /// A read runs unasked, and the tool that acts waits: the server hears it only after the person's yes is posted
    /// and the turn goes on, and once. Both calls end in the audit record.
    /// </summary>
    [Test]
    public async Task AReadRuns_AToolThatActsWaitsForTheYes_OverHttp()
    {
        FakeChatClient model = new(Calls("c1", "gate_look"), Calls("c2", "gate_turn"), Says("done"));
        Running host = await StartAsync(_chats, model, trusted: true);
        string chat = await OpenChatAsync(host);

        using HttpResponseMessage sent = await PostMessageAsync(host, chat);
        string request = (await EventsOf(sent)).OfType<ApprovalRequested>().Single().RequestId!;
        string[] heardBeforeTheYes = [.. _gate.Calls.Select(call => call.Name)];
        using HttpResponseMessage answered = await host.Client.PostAsJsonAsync(
            $"/v1/sessions/{chat}/approvals/{request}/answer",
            new ApprovalAnswerRequest(ApprovalChoice.Approved.Wire()));
        string[] heardBeforeGoingOn = [.. _gate.Calls.Select(call => call.Name)];
        using HttpResponseMessage wentOn = await host.Client.PostAsync($"/v1/sessions/{chat}/approvals/continue", null);
        await EventsOf(wentOn);

        var ended = host.Parts.Audit.Records.Where(record => record.Stage == AuditStage.Ended).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(heardBeforeTheYes, Is.EqualTo(new[] { "look" }));
            Assert.That(answered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(heardBeforeGoingOn, Is.EqualTo(new[] { "look" }), "an answer runs nothing");
            Assert.That(_gate.Calls.Select(call => call.Name), Is.EqualTo(new[] { "look", "turn" }));
            Assert.That(ended.Select(record => (record.Tool, record.Outcome)),
                Is.EqualTo(new (string, AuditOutcome?)[]
                {
                    ("gate_look", AuditOutcome.Ran), ("gate_turn", AuditOutcome.Ran)
                }));
        });
    }

    /// <summary>A host of the API with the server named in its settings, on a test server and the chats given.</summary>
    private async Task<Running> StartAsync(KeptChats chats, IChatClient? model = null, bool trusted = false)
    {
        McpServerOptions settings = _gate.Accept();
        settings.Trusted = trusted;
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Api:ApiKey"] = Key;
        var servers = new Dictionary<string, McpServerOptions> { ["gate"] = settings };
        ServersHost.HostsParts parts = ServersHost.AddServers(builder, servers, agent => agent.Api(), model);
        chats.AddTo(builder.Services);
        WebApplication app = builder.Build();
        app.UseLouisAgent();
        await app.StartAsync();

        _started.Add(app);
        HttpClient client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(KeyHeader, Key);
        return new Running(app, client, parts);
    }

    /// <summary>Opens a chat that needs the server, which a host that has its tools gives.</summary>
    private static async Task<string> OpenChatAsync(Running host)
    {
        var opening = new CreateSessionRequest(null, null, null, ["gate"]);
        using HttpResponseMessage opened = await host.Client.PostAsJsonAsync("/v1/sessions", opening,
            SessionJson.SnakeCase);
        opened.EnsureSuccessStatusCode();
        return (await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!.SessionId;
    }

    /// <summary>Sends the chat a message and reads its answer to the end.</summary>
    private static async Task<(HttpStatusCode Status, string Body)> SendAsync(Running host, string chat)
    {
        using HttpResponseMessage answer = await PostMessageAsync(host, chat);
        return (answer.StatusCode, await answer.Content.ReadAsStringAsync());
    }

    /// <summary>Posts a message to the chat, the answer's body not yet read.</summary>
    private static Task<HttpResponseMessage> PostMessageAsync(Running host, string chat) =>
        host.Client.PostAsJsonAsync($"/v1/sessions/{chat}/messages", new SendMessageRequest("look", null));

    /// <summary>What <c>GET /v1/toolsets</c> says now.</summary>
    private static Task<string> ToolsetsAsync(Running host) => host.Client.GetStringAsync("/v1/toolsets");

    /// <summary>The toolset called <c>gate</c> in what the API said.</summary>
    private static JsonElement RowOf(string toolsets) => JsonDocument.Parse(toolsets).RootElement
        .GetProperty("toolsets").EnumerateArray().Single(row => row.GetProperty("name").GetString() == "gate");

    /// <summary>The events a streamed answer carried, read as a chat reads them.</summary>
    private static async Task<List<SessionEvent>> EventsOf(HttpResponseMessage response)
    {
        var events = new List<SessionEvent>();
        await using Stream stream = await response.Content.ReadAsStreamAsync();
        await foreach (SessionEvent streamed in SessionStreamReader.ReadAsync(stream, CancellationToken.None))
            events.Add(streamed);
        return events;
    }

    /// <summary>Nothing an answer says holds where the server is.</summary>
    private void AssertNoAddress(string said) =>
        Assert.That(said, Does.Not.Contain($"{_gate.Address.Port}").And.Not.Contain(_gate.Address.Host));

    /// <summary>A model that says these words.</summary>
    private static FakeChatClient Answers(string words) => new(Says(words));

    /// <summary>The model's next reply: these words.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says(string words) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, words));

    /// <summary>The model asking for this tool, with no arguments.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Calls(string id, string tool) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent(id, tool, new Dictionary<string, object?>())]));

    /// <summary>One run of the API: its host, a client with the key, and what the host keeps.</summary>
    private sealed record Running(WebApplication App, HttpClient Client, ServersHost.HostsParts Parts);
}
