using LouisAgent.Api.Contracts;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints;
using LouisAgent.Api.Sessions;
using LouisAgent.Choices;
using LouisAgent.Api.Testing;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Routing;

/// <summary>
/// The guide's door: a visitor with no key and no sign-in may open a session as one of the identities the host names
/// open, with only that identity's own toolsets, a few times a day from one address across them all; the calls on such
/// a session pass. Everything else stays behind the key, and a shut door changes nothing.
/// </summary>
public class OpenDoorTests
{
    /// <summary>The API's key.</summary>
    private const string Key = "test-key";

    /// <summary>The run an operator names.</summary>
    private const string Run = "20261123-061952-guide";

    /// <summary>An open identity: a second one beside the test agent, on one of its voices, with no packs.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>Another open identity, as a showroom's business is beside the guide.</summary>
    private static readonly FakeIdentity Shop = new("shop", voice: TestAgent.OtherVoice);

    /// <summary>Two conversations a day from one address, with the guide or the shop.</summary>
    private static OpenDoorOptions Door => SaltedDoor(null);

    /// <summary>The same door, its visitors' day tags hashed with the salt given; none tags no visitor.</summary>
    private static OpenDoorOptions SaltedDoor(string? salt) => new()
    {
        Identities = ["guide", "shop"],
        SessionsPerDay = 2,
        VisitorSalt = salt
    };

    /// <summary>A host with the test agent, the guide and the shop, behind the key, its door as given.</summary>
    private static WebApplication Host(OpenDoorOptions door) =>
        ApiTestHost.Build(Key, moreIdentities: [Guide, Shop], openDoor: door);

    /// <summary>Asks the API to open a session with this body, with no key.</summary>
    private static async Task<HttpResponseMessage> OpenAsync(HttpClient client, CreateSessionRequest body) =>
        await client.PostAsJsonAsync("/v1/sessions", body, SessionJson.SnakeCase);

    /// <summary>A session in this identity, or in none, and nothing else asked for.</summary>
    private static CreateSessionRequest As(string? identity) => new(null, null, null, Identity: identity);

    /// <summary>
    /// Each open identity's session opens with no key, in that identity and no other, and its own calls pass.
    /// </summary>
    [TestCase("guide")]
    [TestCase("shop")]
    public async Task AVisitor_OpensAnOpenIdentity_AndItsCallsPass(string identity)
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();

        using var opened = await OpenAsync(client, As(identity));
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        string id = body.RootElement.GetProperty("session_id").GetString()!;
        client.DefaultRequestHeaders.Add(ApiHeaders.ChatSecret, body.RootElement.GetProperty("secret").GetString());
        using var read = await client.GetAsync($"/v1/sessions/{id}");
        using var closed = await client.DeleteAsync($"/v1/sessions/{id}");

        Assert.Multiple(() =>
        {
            Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(body.RootElement.GetProperty("identity").GetString(), Is.EqualTo(identity));
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(closed.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>
    /// The body's toolsets are not the visitor's to choose: the session gets the identity's own, nothing more.
    /// </summary>
    [Test]
    public async Task AnOpenSession_GetsOnlyTheIdentitysToolsets()
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();

        var asking = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire(), TestToolset.Web.Wire()],
            Identity: "shop");
        using var opened = await OpenAsync(client, asking);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(body.RootElement.GetProperty("toolsets").EnumerateArray(), Is.Empty);
    }

    /// <summary>
    /// An open identity that may ask other agents (the site's guide) gets the <c>agents</c> toolset beside
    /// its own, where this instance can reach an agent; one that names none doesn't (the shop, above).
    /// </summary>
    [Test]
    public async Task AnOpenIdentityThatCallsOthers_GetsTheAgentsToolset()
    {
        var caller = new FakeIdentity("caller", voice: TestAgent.OtherVoice, calls: ["shop"]);
        await using var app = ApiTestHost.Build(Key, moreIdentities: [caller, Shop],
            openDoor: new OpenDoorOptions
            {
                Identities = ["caller"],
                SessionsPerDay = 2
            },
            agentPeers: new Dictionary<string, Uri> { ["self"] = new("http://localhost:8080/") });
        await app.StartAsync();

        using var opened = await OpenAsync(app.GetTestClient(), As("caller"));
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(body.RootElement.GetProperty("toolsets").EnumerateArray().Select(t => t.GetString()),
            Is.EqualTo(new[] { CoreToolset.Agents.Wire() }));
    }

    /// <summary>
    /// An operator's run (an eval) presents the key and names its run: it gets the open identity exactly as
    /// a visitor does, its own toolsets and nothing the body asks for, but keeps its run tag, and is no visitor's
    /// session in the ledger. Without the key, or without a run, it is a visitor's, as the guide's own calls to the
    /// showroom are.
    /// </summary>
    [TestCase(true, Run, Run, null)]
    [TestCase(true, null, null, "open-door")]
    [TestCase(false, Run, null, "open-door")]
    public async Task AKeyedOpeningThatNamesARun_KeepsItsRun_AndGetsTheIdentityAsAVisitorDoes(bool keyed,
        string? run, string? keptRun, string? service)
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();
        if (keyed) client.DefaultRequestHeaders.Add("x-api-key", Key);
        var asking = new CreateSessionRequest("guide-what-is.1", run, null, [TestToolset.Files.Wire()],
            Identity: "guide");

        using var opened = await OpenAsync(client, asking);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(body.RootElement.GetProperty("run").GetString(), Is.EqualTo(keptRun));
        Assert.That(body.RootElement.GetProperty("service").GetString(), Is.EqualTo(service));
        Assert.That(body.RootElement.GetProperty("toolsets").EnumerateArray(), Is.Empty, "the identity's own: none");
    }

    /// <summary>
    /// A chat an agent asks for in an operator's run keeps how deep it sits and the turn it was asked from, as it does
    /// where no door is open.
    /// </summary>
    [Test]
    public async Task AChatAskedForInAnOperatorsRun_KeepsItsDepthAndItsParent()
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("x-api-key", Key);
        var asker = new CreateSessionRequest(null, Run, null, Identity: "guide");
        using var guide = await OpenAsync(client, asker);
        string parent = $"{IdOf(await guide.Content.ReadAsStringAsync())}#1";

        using var opened = await OpenAsync(client, AskedFor(Run, depth: 1, parent));
        var shop = SessionOf(app, await opened.Content.ReadAsStringAsync());

        Assert.Multiple(() =>
        {
            Assert.That(shop.Depth, Is.EqualTo(1));
            Assert.That(shop.Tags.Parent, Is.EqualTo(parent));
            Assert.That(shop.Chain, Is.EqualTo(new[] { "guide", "shop" }));
        });
    }

    /// <summary>
    /// An operator's run asks no deeper than the host allows, and an agent already in its chain of asks isn't asked
    /// again.
    /// </summary>
    [TestCase(5, "shop", "between 0 and 4")]
    [TestCase(1, "guide", "already in this chain of asks")]
    public async Task AnOperatorsRun_IsHeldToTheDepthAndTheChain(int depth, string identity, string reason)
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("x-api-key", Key);
        var asker = new CreateSessionRequest(null, Run, null, Identity: "guide");
        using var guide = await OpenAsync(client, asker);
        string parent = $"{IdOf(await guide.Content.ReadAsStringAsync())}#1";

        using var refused = await OpenAsync(client, AskedFor(Run, depth, parent, identity));
        string text = await refused.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(text, Does.Contain(reason));
        });
    }

    /// <summary>
    /// A depth and a parent in a visitor's body are dropped with the rest it may not choose: with no key, whatever run
    /// it names, or with the key and no run.
    /// </summary>
    [TestCase(false, null)]
    [TestCase(false, Run)]
    [TestCase(true, null)]
    public async Task AVisitorsDepthAndParent_AreDropped(bool keyed, string? run)
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();
        if (keyed) client.DefaultRequestHeaders.Add("x-api-key", Key);

        using var opened = await OpenAsync(client, AskedFor(run, depth: 1, "sess_elsewhere#3"));
        var shop = SessionOf(app, await opened.Content.ReadAsStringAsync());

        Assert.Multiple(() =>
        {
            Assert.That(shop.Depth, Is.Zero);
            Assert.That(shop.Tags.Parent, Is.Null);
            Assert.That(shop.FromAVisitor, Is.True);
        });
    }

    /// <summary>A chat with an open identity asked for from this turn, this deep, in this run or in none.</summary>
    private static CreateSessionRequest AskedFor(string? run, int depth, string parent, string identity = "shop") =>
        new(null, run, null, Depth: depth, Parent: parent, Identity: identity);

    /// <summary>The session a created reply names, as the host holds it.</summary>
    private static AgentSession SessionOf(WebApplication app, string reply) =>
        app.Services.GetRequiredService<AgentSessions>().Get(IdOf(reply))!;

    /// <summary>
    /// A visitor's session is tagged with their day's keyed hash, from the address the door counted, never the
    /// address itself; an operator's run, or a host with no salt, tags none.
    /// </summary>
    [TestCase(false, "a-secret", true)]
    [TestCase(true, "a-secret", false)]
    [TestCase(false, null, false)]
    public async Task AVisitorsSession_IsTaggedWithTheirDaysHash(bool operatorsRun, string? salt, bool tagged)
    {
        await using var app = Host(SaltedDoor(salt));
        await app.StartAsync();
        var client = app.GetTestClient();
        if (operatorsRun) client.DefaultRequestHeaders.Add("x-api-key", Key);
        var asking = new CreateSessionRequest(null, operatorsRun ? "20261127-run" : null, null, Identity: "guide");

        using var opened = await OpenFromAsync(client, "203.0.113.7", asking);
        string? visitor = app.Services.GetRequiredService<AgentSessions>()
            .Get(IdOf(await opened.Content.ReadAsStringAsync()))!.Tags.Visitor;

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        if (!tagged)
        {
            Assert.That(visitor, Is.Null);
            return;
        }

        Assert.That(visitor, Does.Match("^[0-9a-f]{64}$"));
        Assert.That(visitor, Does.Not.Contain("203.0.113.7"));
    }

    /// <summary>Any identity the door doesn't name, or none, is behind the key as before.</summary>
    [Test]
    public async Task AnotherIdentity_StaysBehindTheKey()
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();

        foreach (string? identity in new[] { TestAgent.Name, null })
        {
            using var opened = await OpenAsync(client, As(identity));
            Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), identity ?? "(none)");
        }
    }

    /// <summary>
    /// The day's cap is one across every open identity: past it the door says so with a 429, whichever identity is
    /// asked for, and a session of someone else's is still not reachable.
    /// </summary>
    [Test]
    public async Task TheCap_CountsAcrossTheOpenIdentities()
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();
        using var keyed = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        keyed.Content = JsonContent.Create(As(null), options: SessionJson.SnakeCase);
        keyed.Headers.Add("x-api-key", Key);
        using var theirs = await client.SendAsync(keyed);
        string theirId = JsonDocument.Parse(await theirs.Content.ReadAsStringAsync()).RootElement
            .GetProperty("session_id").GetString()!;

        using var first = await OpenAsync(client, As("guide"));
        using var second = await OpenAsync(client, As("shop"));
        using var third = await OpenAsync(client, As("guide"));
        string text = await third.Content.ReadAsStringAsync();
        using var peek = await client.GetAsync($"/v1/sessions/{theirId}");

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(third.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(text, Does.Contain(ApiErrorKind.RateLimit.Wire()));
            Assert.That(peek.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "a keyed session is not the door's");
        });
    }

    /// <summary>
    /// A session the host doesn't have, as a visitor's is after the host restarts: the
    /// door lets the message through, so the visitor hears it is gone (404) and not that a key is missing (401), and
    /// the page ends the chat with its own words for a restart. A shut door changes nothing: the key's rules stand.
    /// </summary>
    [Test]
    public async Task AMessageToASessionTheHostDoesNotHave_IsGone_NotLocked()
    {
        await using var open = Host(Door);
        await using var shut = Host(OpenDoorOptions.Shut);
        await open.StartAsync();
        await shut.StartAsync();
        const string Path = "/v1/sessions/sess_from_before_the_restart/messages";
        var message = new SendMessageRequest("Which demo is like my business?", null);

        using var gone = await open.GetTestClient().PostAsJsonAsync(Path, message, SessionJson.SnakeCase);
        string text = await gone.Content.ReadAsStringAsync();
        using var locked = await shut.GetTestClient().PostAsJsonAsync(Path, message, SessionJson.SnakeCase);

        Assert.Multiple(() =>
        {
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(text, Does.Contain(ApiErrorKind.NotFound.Wire()));
            Assert.That(locked.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "a shut door changes nothing");
        });
    }

    /// <summary>
    /// A session an admitted session asks for counts as one of the visitor's: the server opens the shop for the
    /// guide's turn, from its own address with the key, and the door
    /// counts it as the visitor's, admits it so the visitor's window may carry on in it, and leaves the server's own
    /// address uncounted.
    /// </summary>
    [Test]
    public async Task ASessionTheGuideAsksFor_CountsAsTheVisitors_AndIsAdmitted()
    {
        await using var app = Host(Door);
        await app.StartAsync();
        var client = app.GetTestClient();

        // The visitor opens the guide: one of their two today.
        using var guide = await OpenFromAsync(client, "203.0.113.5", As("guide"));
        string guideReply = await guide.Content.ReadAsStringAsync();
        string guideId = IdOf(guideReply);

        // The guide's turn asks the shop: the server's own call, with the key, the guide's turn as its parent.
        using var asked = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        var forTheGuide = new CreateSessionRequest(null, null, null, Parent: $"{guideId}#1", Identity: "shop");
        asked.Content = JsonContent.Create(forTheGuide, options: SessionJson.SnakeCase);
        asked.Headers.Add("x-api-key", Key);
        asked.Headers.Add("X-Forwarded-For", "127.0.0.1");
        using var child = await client.SendAsync(asked);
        string childId = IdOf(await child.Content.ReadAsStringAsync());

        // The visitor's window carries on in it with the secret of the guide's chat, which it already holds.
        using var childsRead = new HttpRequestMessage(HttpMethod.Get, $"/v1/sessions/{childId}");
        childsRead.Headers.Add(ApiHeaders.ChatSecret,
            JsonDocument.Parse(guideReply).RootElement.GetProperty("secret").GetString());
        using var childsCall = await client.SendAsync(childsRead);
        using var third = await OpenFromAsync(client, "203.0.113.5", As("guide"));
        using var someoneElse = await OpenFromAsync(client, "127.0.0.1", As("guide"));

        Assert.Multiple(() =>
        {
            Assert.That(child.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(childsCall.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the visitor's window may carry on");
            Assert.That(third.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests), "the shop was the second");
            Assert.That(someoneElse.StatusCode, Is.EqualTo(HttpStatusCode.Created), "the server's address is free");
        });
    }

    /// <summary>Asks the API to open a session with this body, with no key, from this address.</summary>
    private static async Task<HttpResponseMessage> OpenFromAsync(HttpClient client, string address,
        CreateSessionRequest body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        request.Content = JsonContent.Create(body, options: SessionJson.SnakeCase);
        request.Headers.Add("X-Forwarded-For", address);
        return await client.SendAsync(request);
    }

    /// <summary>The session id in a created reply.</summary>
    private static string IdOf(string reply) =>
        JsonDocument.Parse(reply).RootElement.GetProperty("session_id").GetString()!;

    /// <summary>
    /// A shut door (no identity named, or no cap) changes nothing: the guide is behind the key like the rest.
    /// </summary>
    [TestCase(new[] { "guide" }, 0)]
    [TestCase(new string[0], 2)]
    public async Task AShutDoor_ChangesNothing(string[] identities, int cap)
    {
        await using var app = Host(new OpenDoorOptions
        {
            Identities = identities,
            SessionsPerDay = cap
        });
        await app.StartAsync();
        var client = app.GetTestClient();

        using var opened = await OpenAsync(client, As("guide"));

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>The door admits a named identity whatever its case, and names it as the host does.</summary>
    [TestCase("guide", "guide")]
    [TestCase("SHOP", "shop")]
    [TestCase("nobody", null)]
    [TestCase(null, null)]
    public void TheDoor_AdmitsTheIdentitiesItNames(string? asked, string? admitted) =>
        Assert.That(Door.Admits(asked), Is.EqualTo(admitted));
}
