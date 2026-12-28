using System.Net.Http.Json;
using System.Security.Claims;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Tests.Tenancy;
using LouisAgent.Choices;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Hosting;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Audit;

/// <summary>
/// The API in memory as the audit coverage drives it, its record kept in a sink of its own: a chat opened, sent words,
/// answered and gone on, each request coming as the caller a test names. Every request carries a signed-in person's
/// cookie, which counts only on the web's own call. An API whose agents ask the desk's agent listens on a port of this
/// machine and names itself as its peer, since an ask reaches its agent over HTTP, with the key, as between hosts.
/// </summary>
internal sealed class AuditedApi : IAsyncDisposable
{
    /// <summary>The API's key, which is also the key it sends itself when one of its agents asks another.</summary>
    public const string Key = "coverage-key";

    /// <summary>The key as the record names it, by the setting that holds it.</summary>
    public static readonly AuditPrincipal TheKey = new(PrincipalKind.SharedKey, "Api:ApiKey");

    /// <summary>The signed-in person as the record names them, by their tenant and their user.</summary>
    public static readonly AuditPrincipal Ann = new(PrincipalKind.Account, "tenant-1/ann");

    /// <summary>The agent that keeps the desk: its own voice, on the desk's tools.</summary>
    private static readonly FakeIdentity Desk = new(DeskModel.DeskAgent, packs: [HostAuditTools.ToolsetName],
        voice: TestAgent.OtherVoice);

    /// <summary>The agent at the front, which asks the desk's agent and has no tools of its own.</summary>
    public static readonly FakeIdentity Front = new("front", voice: TestAgent.OtherVoice,
        calls: [DeskModel.DeskAgent]);

    /// <summary>What a request presents, as the key gate reads it.</summary>
    public enum Caller
    {
        /// <summary>The API's key alone.</summary>
        Key,

        /// <summary>The signed-in person's cookie on the web's own call.</summary>
        SignedIn,

        /// <summary>The key and the signed-in person's cookie on the web's own call, together.</summary>
        KeyAndSignedIn,

        /// <summary>Neither: a visitor at the open door, or anyone with the key check off.</summary>
        Nobody,
    }

    /// <summary>A chat the API opened, and the secret a visitor's sends back with every call.</summary>
    /// <param name="Id">The session's id.</param>
    /// <param name="Secret">A visitor's chat's secret; none for any other chat.</param>
    public sealed record Chat(string Id, string? Secret);

    private readonly WebApplication _app;
    private readonly HttpClient _client;

    private AuditedApi(WebApplication app, HttpClient client, InMemoryAuditSink sink)
    {
        _app = app;
        _client = client;
        Sink = sink;
    }

    /// <summary>The API's own record.</summary>
    public InMemoryAuditSink Sink { get; }

    /// <summary>Every line the API's record kept: the calls', then the decisions'.</summary>
    public IReadOnlyList<AuditEvent> Lines => [.. Sink.Records, .. Sink.Decisions];

    /// <summary>The API's open door, which tags a visitor's day.</summary>
    public OpenDoor Door => _app.Services.GetRequiredService<OpenDoor>();

    /// <summary>
    /// Starts the API with its key check on, or off on purpose, its door as given, listening on a port when its agents
    /// ask the desk's agent, and keeping a lasting hash key when one is given.
    /// </summary>
    public static async Task<AuditedApi> StartAsync(bool keyCheckOff = false, OpenDoorOptions? door = null,
        bool asksAgents = false, string? hashKey = null)
    {
        var sink = new InMemoryAuditSink();
        AgentHostContext? host = null;
        var app = ApiTestHost.Build(keyCheckOff ? null : Key, model: DeskModel.Create(),
            morePacks: [HostAuditTools.Pack], moreIdentities: [Desk, Front], openDoor: door,
            services: (builder, built) =>
            {
                host = built;
                new PlayedAccounts("ann", "tenant-1").AddTo(builder.Services);
            },
            beforeTheGate: gate => gate.Use(WithAnnsCookie),
            onAPort: asksAgents, llm: asksAgents ? TestModels.HaikuAndQwen() : null, audit: sink);
        await app.StartAsync();
        if (hashKey is not null) host!.Agent.AuditHashKey = hashKey;
        if (!asksAgents) return new AuditedApi(app, app.GetTestClient(), sink);

        var address = new Uri(app.Services.GetRequiredService<IServer>().Features
            .GetRequiredFeature<IServerAddressesFeature>().Addresses.Single());
        host!.Agent.AgentPeers = new Dictionary<string, Uri> { [AskAgentTools.Self] = address };
        host.Agent.PeerKeys = new Dictionary<string, string> { [AskAgentTools.Self] = Key };
        return new AuditedApi(app, new HttpClient { BaseAddress = address }, sink);
    }

    /// <summary>The session the API holds by this id.</summary>
    public AgentSession Held(string id) => _app.Services.GetRequiredService<AgentSessions>().Get(id)!;

    /// <summary>Opens a chat as the caller, with this body, and gives it back with its secret.</summary>
    public async Task<Chat> OpenAsync(Caller caller, CreateSessionRequest body)
    {
        using var response = await SendAsync(caller, HttpMethod.Post, "/v1/sessions", null, Json(body));
        var opened = await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase);
        return new Chat(opened!.SessionId, opened.Secret);
    }

    /// <summary>Sends the chat these words as the caller, and reads its turn to the end.</summary>
    public Task SayAsync(Caller caller, Chat chat, string words) =>
        RunAsync(caller, HttpMethod.Post, $"/v1/sessions/{chat.Id}/messages", chat,
            Json(new SendMessageRequest(words, null)));

    /// <summary>Answers a request of the chat as the caller, yes or no.</summary>
    public Task AnswerAsync(Caller caller, Chat chat, string request, bool approve)
    {
        var choice = approve ? ApprovalChoice.Approved : ApprovalChoice.Rejected;
        return RunAsync(caller, HttpMethod.Post, $"/v1/sessions/{chat.Id}/approvals/{request}/answer", chat,
            Json(new ApprovalAnswerRequest(choice.Wire())));
    }

    /// <summary>Has the chat go on as the caller once its requests are answered, and reads its turn to the end.</summary>
    public Task GoOnAsync(Caller caller, Chat chat) =>
        RunAsync(caller, HttpMethod.Post, $"/v1/sessions/{chat.Id}/approvals/continue", chat, null);

    /// <summary>The last request for approval the record holds, and the chat it was asked in.</summary>
    public (Chat Chat, string Request) LastAsked()
    {
        var asked = Sink.Decisions.Last(line => line.Decided == DecisionKind.Asked);
        return (new Chat(asked.Session!, null), asked.Request!);
    }

    /// <summary>Stops the API and lets its client go.</summary>
    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    /// <summary>Sends one request as the caller and reads its answer whole, which must be a success.</summary>
    private async Task RunAsync(Caller caller, HttpMethod method, string path, Chat chat, HttpContent? body)
    {
        using var response = await SendAsync(caller, method, path, chat, body);
        await response.Content.ReadAsStringAsync();
    }

    /// <summary>One request as the caller, failing the test when the API refuses it.</summary>
    private async Task<HttpResponseMessage> SendAsync(Caller caller, HttpMethod method, string path, Chat? chat,
        HttpContent? body)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body;
        if (caller is Caller.Key or Caller.KeyAndSignedIn) request.Headers.Add("x-api-key", Key);
        if (caller is Caller.SignedIn or Caller.KeyAndSignedIn)
            request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        if (chat?.Secret is { } secret) request.Headers.Add(ApiHeaders.ChatSecret, secret);
        var response = await _client.SendAsync(request);
        if (response.IsSuccessStatusCode) return response;

        string refusal = await response.Content.ReadAsStringAsync();
        Assert.Fail($"{method} {path} as {caller}: {response.StatusCode} {refusal}");
        return response;
    }

    /// <summary>A body as the sessions API reads it.</summary>
    private static JsonContent Json<T>(T body) => JsonContent.Create(body, options: SessionJson.SnakeCase);

    /// <summary>Puts the signed-in person's cookie on the request, as the accounts' middleware would.</summary>
    private static Task WithAnnsCookie(HttpContext context, RequestDelegate next)
    {
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "ann")], "cookie"));
        return next(context);
    }
}
