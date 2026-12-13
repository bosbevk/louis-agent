using System.Net;
using System.Security.Claims;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions.Opening;

/// <summary>
/// Only the operator, with the key, may open a chat on a pair other than the host's default, and an open identity only
/// in an eval run; a visitor, a signed-in person, the chats asked for from theirs and a chat asked for held stay on the
/// default, each told why and which pair they may use, and a chat of theirs brought back off the default answers as
/// gone.
/// </summary>
public class ModelGateTests
{
    private const string Key = "test-key";

    /// <summary>The header the test's own middleware reads the signed-in person from.</summary>
    private const string PersonHeader = "x-test-person";

    /// <summary>An open identity a visitor talks to with no key.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>Who opens a chat on a pair other than the default, and is refused for it.</summary>
    public enum Opener
    {
        VisitorAtTheDoor,
        KeyedAtTheDoorWithNoRun,
        SignedInPerson,
        KeyedChildOfAPersonsChat,
        KeyedLookupUnderAPersonsChat,
        KeyedChildOfAVisitorsChat,
        KeyedChildOfAPersonsGoneChat,
        KeyedOpeningMarkedHeld,
        KeyedRunAtTheDoorMarkedHeld
    }

    /// <summary>
    /// Each opener but the operator is refused another pair with a 400 that says why and names the default pair, and
    /// no other; a keyed opening of an open identity is told to bring its run.
    /// </summary>
    [TestCase(Opener.VisitorAtTheDoor, "Only the operator")]
    [TestCase(Opener.KeyedAtTheDoorWithNoRun, "'run' tag")]
    [TestCase(Opener.SignedInPerson, "Only the operator")]
    [TestCase(Opener.KeyedChildOfAPersonsChat, "Only the operator")]
    [TestCase(Opener.KeyedLookupUnderAPersonsChat, "Only the operator")]
    [TestCase(Opener.KeyedChildOfAVisitorsChat, "Only the operator")]
    [TestCase(Opener.KeyedChildOfAPersonsGoneChat, "Only the operator")]
    [TestCase(Opener.KeyedOpeningMarkedHeld, "Only the operator")]
    [TestCase(Opener.KeyedRunAtTheDoorMarkedHeld, "Only the operator")]
    public async Task AnotherPair_IsRefused_NamingOnlyTheDefault(Opener opener, string reason)
    {
        await using var app = await StartAsync(new InMemorySessionStore());

        using var refused = await OpenAsAsync(app, opener, "qwen", "off");
        string said = await refused.Content.ReadAsStringAsync();

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), said);
        Assert.That(said, Does.Contain(reason).And.Contain("haiku at low").And.Not.Contain("qwen"));
    }

    /// <summary>The same openers naming the default pair open, so the gate refused only the pair.</summary>
    [TestCase(Opener.VisitorAtTheDoor)]
    [TestCase(Opener.KeyedAtTheDoorWithNoRun)]
    [TestCase(Opener.SignedInPerson)]
    [TestCase(Opener.KeyedChildOfAPersonsChat)]
    [TestCase(Opener.KeyedLookupUnderAPersonsChat)]
    [TestCase(Opener.KeyedChildOfAVisitorsChat)]
    [TestCase(Opener.KeyedChildOfAPersonsGoneChat)]
    [TestCase(Opener.KeyedOpeningMarkedHeld)]
    [TestCase(Opener.KeyedRunAtTheDoorMarkedHeld)]
    public async Task NamingTheDefault_Opens(Opener opener)
    {
        await using var app = await StartAsync(new InMemorySessionStore());

        using var opened = await OpenAsAsync(app, opener, "haiku", "low");

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created), await opened.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// A keyed chat of the operator's own opens on another pair, and comes back on it after a restart.
    /// </summary>
    [Test]
    public async Task AKeyedChat_OnAnotherPair_Opens_AndSurvivesARestart()
    {
        var store = new InMemorySessionStore();
        string id;
        await using (var before = await StartAsync(store))
        {
            using var opened = await SendAsync(before, Files("qwen", "off"), keyed: true);
            id = (await ReadOpenedAsync(opened)).SessionId;
        }

        await using var after = await StartAsync(store);
        using var read = await SendAsync(after, HttpMethod.Get, $"/v1/sessions/{id}", keyed: true);
        var chat = await read.Content.ReadFromJsonAsync<SessionReply>(SessionJson.SnakeCase);

        Assert.That((chat!.Model, chat.Effort), Is.EqualTo(("qwen", "off")));
    }

    /// <summary>A keyed opening of an open identity that brings its run is an eval's, and opens on its pair.</summary>
    [Test]
    public async Task AKeyedDoorOpening_WithItsRun_OpensOnThePair()
    {
        await using var app = await StartAsync(new InMemorySessionStore());
        var run = new CreateSessionRequest("task_1", "eval_1", null, Model: "qwen", Effort: "off", Identity: "guide");

        using var opened = await SendAsync(app, run, keyed: true);
        var reply = await ReadOpenedAsync(opened);

        Assert.That((reply.Model, reply.Effort), Is.EqualTo(("qwen", "off")));
    }

    /// <summary>
    /// A person's chat stored on a pair the host still lists but doesn't run as its default answers its owner as
    /// gone: only the operator's own chat runs off the default, brought back as much as created.
    /// </summary>
    [Test]
    public async Task APersonsChatBroughtBack_OffTheDefault_IsGone()
    {
        var store = new InMemorySessionStore();
        var onQwen = new SessionRequest([TestToolset.Files.Wire()], Pair: new ModelPair("qwen", ThinkingEffort.Off),
            Owner: ChatOwner.Person("ann"));
        await store.SaveOpeningAsync(new StoredSession("sess_ann", onQwen, DateTimeOffset.UtcNow, "You help."));
        await using var app = await StartAsync(store);

        using var read = await SendAsync(app, HttpMethod.Get, "/v1/sessions/sess_ann", person: "ann");

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>Opens a chat as this opener on these two words, making the chat it is asked for from first.</summary>
    private static async Task<HttpResponseMessage> OpenAsAsync(WebApplication app, Opener opener, string model,
        string effort) =>
        opener switch
        {
            Opener.VisitorAtTheDoor => await SendAsync(app, Guided(model, effort), address: "203.0.113.5"),
            Opener.KeyedAtTheDoorWithNoRun => await SendAsync(app, Guided(model, effort), keyed: true),
            Opener.SignedInPerson => await SendAsync(app, Files(model, effort), person: "ann"),
            Opener.KeyedChildOfAPersonsChat => await SendAsync(app,
                Files(model, effort) with
                {
                    Depth = 1,
                    Parent = await PersonsChatAsync(app),
                    Role = TestAgent.Researcher
                },
                keyed: true),
            Opener.KeyedLookupUnderAPersonsChat => await SendAsync(app, Lookup(model, effort,
                await PersonsChatAsync(app, [TestToolset.Web.Wire()], TestAgent.Voice)), keyed: true),
            Opener.KeyedChildOfAVisitorsChat => await SendAsync(app,
                Files(model, effort) with
                {
                    Depth = 1,
                    Parent = await VisitorsChatAsync(app),
                    Service = OpenDoor.LedgerService
                }, keyed: true),
            Opener.KeyedChildOfAPersonsGoneChat => await SendAsync(app,
                Files(model, effort) with
                {
                    Depth = 1,
                    Parent = await PersonsGoneChatAsync(app)
                }, keyed: true),
            Opener.KeyedOpeningMarkedHeld => await SendAsync(app, Files(model, effort) with { DefaultPairOnly = true },
                keyed: true),
            Opener.KeyedRunAtTheDoorMarkedHeld => await SendAsync(app,
                Guided(model, effort) with
                {
                    Task = "task_1",
                    Run = "eval_1",
                    DefaultPairOnly = true
                }, keyed: true),
            _ => throw new ArgumentOutOfRangeException(nameof(opener), opener, null)
        };

    /// <summary>A chat Ann opens, signed in, with these toolsets and role, as the parent a chat names.</summary>
    private static async Task<string> PersonsChatAsync(WebApplication app, List<string>? toolsets = null,
        string? role = null)
    {
        var hers = new CreateSessionRequest(null, null, null, toolsets ?? [TestToolset.Files.Wire()], Role: role);
        using var opened = await SendAsync(app, hers, person: "ann");
        return $"{(await ReadOpenedAsync(opened)).SessionId}#1";
    }

    /// <summary>A visitor's chat with the guide, opened at the door, as the parent a chat names.</summary>
    private static async Task<string> VisitorsChatAsync(WebApplication app)
    {
        using var opened = await SendAsync(app, Guided(null, null), address: "198.51.100.7");
        return $"{(await ReadOpenedAsync(opened)).SessionId}#1";
    }

    /// <summary>
    /// A chat Ann opened on a pair this host no longer has, kept in its store, as the parent a chat names.
    /// </summary>
    private static async Task<string> PersonsGoneChatAsync(WebApplication app)
    {
        var onGpt = new SessionRequest([TestToolset.Files.Wire()], Pair: new ModelPair("gpt", ThinkingEffort.Low),
            Owner: ChatOwner.Person("ann"));
        var store = app.Services.GetRequiredService<ISessionStore>();
        await store.SaveOpeningAsync(new StoredSession("sess_gone", onGpt, DateTimeOffset.UtcNow, "You help."));
        return "sess_gone#1";
    }

    /// <summary>A chat with the files toolset on these two words.</summary>
    private static CreateSessionRequest Files(string? model, string? effort) =>
        new(null, null, null, [TestToolset.Files.Wire()], Model: model, Effort: effort);

    /// <summary>A chat with the guide, the open identity, on these two words.</summary>
    private static CreateSessionRequest Guided(string? model, string? effort) =>
        new(null, null, null, Model: model, Effort: effort, Identity: "guide");

    /// <summary>A lookup agent with the web's fetch, under this parent, on these two words.</summary>
    private static CreateSessionRequest Lookup(string model, string effort, string parent) =>
        new(null, null, null, Depth: 1, Parent: parent, Model: model, Effort: effort, Tool: "FetchUrl",
            Role: TestAgent.Lookup);

    /// <summary>
    /// The API behind the key on haiku at low with qwen at off beside it, the guide open to visitors, people signed
    /// in, its chats in this store.
    /// </summary>
    private static async Task<WebApplication> StartAsync(ISessionStore store)
    {
        var door = new OpenDoorOptions
        {
            Identities = ["guide"],
            SessionsPerDay = 20
        };
        var app = ApiTestHost.Build(Key, moreIdentities: [Guide], openDoor: door, llm: TestModels.HaikuAndQwen(),
            beforeTheGate: PlayThePerson, services: (builder, _) => builder.Services.AddSingleton(store));
        await app.StartAsync();
        return app;
    }

    /// <summary>Asks for a chat as the key, a signed-in person or a visitor at an address.</summary>
    private static Task<HttpResponseMessage> SendAsync(WebApplication app, CreateSessionRequest body,
        bool keyed = false, string? person = null, string? address = null) =>
        SendAsync(app, HttpMethod.Post, "/v1/sessions", keyed, person, address, body);

    /// <summary>
    /// A call as the key, a signed-in person or a visitor at an address, with this body when it has one.
    /// </summary>
    private static async Task<HttpResponseMessage> SendAsync(WebApplication app, HttpMethod method, string path,
        bool keyed = false, string? person = null, string? address = null, CreateSessionRequest? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body, options: SessionJson.SnakeCase);
        if (keyed) request.Headers.Add("x-api-key", Key);
        if (address is not null) request.Headers.Add("X-Forwarded-For", address);
        if (person is not null)
        {
            request.Headers.Add(PersonHeader, person);
            request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
        }

        return await app.GetTestClient().SendAsync(request);
    }

    /// <summary>What a create that had to succeed opened.</summary>
    private static async Task<SessionCreatedReply> ReadOpenedAsync(HttpResponseMessage response)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created),
            await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
    }

    /// <summary>Puts the person the request names in its header on it, as the accounts' cookie would.</summary>
    private static void PlayThePerson(IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Headers[PersonHeader].FirstOrDefault() is { } person)
                context.User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)], "cookie"));
            return next(context);
        });
}
