using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Tenancy;

/// <summary>
/// Who a call to the API is taken for on a host with accounts: a person whose tenant was found, and then nobody else,
/// or the key, or a visitor. Ann is in a tenant here and Ben is in none.
/// </summary>
public class RouteDoorsTests
{
    private const string Key = "test-key";
    private const string Ann = "ann";
    private const string Ben = "ben";

    /// <summary>The header that says whose cookie a test's call brings.</summary>
    private const string CookieOf = "x-test-cookie-of";

    /// <summary>An identity the host opens to visitors.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>One call: whose cookie comes with it, whether the web made it, and whether the key came too.</summary>
    private sealed record Caller(string? Person = null, bool OnTheWeb = false, bool WithKey = false,
        string? Secret = null);

    private static readonly Caller TheKey = new(WithKey: true);
    private static readonly Caller AnnHerself = new(Ann, OnTheWeb: true);

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    /// <summary>Starts the API with its accounts, and with its door open for visitors to the guide.</summary>
    [SetUp]
    public async Task Start()
    {
        var door = new OpenDoorOptions { Identities = [Guide.Name], SessionsPerDay = 5 };
        _app = ApiTestHost.Build(Key, moreIdentities: [Guide], openDoor: door,
            services: (builder, _) => new PlayedAccounts(Ann, "acme").AddTo(builder.Services),
            beforeTheGate: SignIn);
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    /// <summary>Stops it.</summary>
    [TearDown]
    public async Task Stop()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    /// <summary>
    /// The key beside a sign-in gives the person nothing: they reach their own chats, and the key's are not there.
    /// </summary>
    [Test]
    public async Task APersonWithTheKey_IsStillThatPerson()
    {
        var annWithTheKey = AnnHerself with { WithKey = true };
        string programs = (await OpenAsync(TheKey)).SessionId;
        string hers = (await OpenAsync(annWithTheKey)).SessionId;

        Assert.Multiple(async () =>
        {
            Assert.That(await ReadAsync(programs, annWithTheKey), Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await ReadAsync(programs, TheKey), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await ReadAsync(hers, annWithTheKey), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await ReadAsync(hers, AnnHerself), Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>
    /// Somebody signed in who has no tenant here finds nothing, and the key beside them changes that no more than it
    /// does for anybody: the answer is the one of a route that isn't there.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task APersonInNoTenant_FindsNothing(bool withKey)
    {
        var ben = new Caller(Ben, OnTheWeb: true, withKey);
        string programs = (await OpenAsync(TheKey)).SessionId;

        using var chat = await SendAsync(HttpMethod.Get, $"/v1/sessions/{programs}", ben);
        using var model = await SendAsync(HttpMethod.Get, "/v1/model", ben);
        using var opened = await SendAsync(HttpMethod.Post, "/v1/sessions", ben, NewChat());

        Assert.Multiple(async () =>
        {
            Assert.That(new[] { chat.StatusCode, model.StatusCode, opened.StatusCode },
                Is.All.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await model.Content.ReadAsStringAsync(), Does.Contain("This API has no route /v1/model."));
        });
    }

    /// <summary>
    /// The key and the name of a run open a visitors' identity for a program, and not for a person beside it who has no
    /// tenant.
    /// </summary>
    [Test]
    public async Task APersonInNoTenant_WithTheKey_StartsNoRunAtTheVisitorsDoor()
    {
        var run = NewChat(Guide.Name) with { Run = "a-run" };

        using var refused = await SendAsync(HttpMethod.Post, "/v1/sessions", new Caller(Ben, true, true), run);
        using var opened = await SendAsync(HttpMethod.Post, "/v1/sessions", TheKey, run);

        Assert.That((refused.StatusCode, opened.StatusCode),
            Is.EqualTo((HttpStatusCode.NotFound, HttpStatusCode.Created)));
    }

    /// <summary>
    /// A cookie on a call the web didn't make is nobody's, so with the key it is the key's call: the chat it opens is
    /// the key's alone, and not the person's whose cookie came along.
    /// </summary>
    [Test]
    public async Task TheKey_WithACookieTheWebDidntSend_IsTheKeyAlone()
    {
        string opened = (await OpenAsync(new Caller(Ann, WithKey: true))).SessionId;

        Assert.That((await ReadAsync(opened, AnnHerself), await ReadAsync(opened, TheKey)),
            Is.EqualTo((HttpStatusCode.NotFound, HttpStatusCode.OK)));
    }

    /// <summary>
    /// At a route the visitors' door serves, a cookie the web didn't send and a person with no tenant here are a
    /// visitor: their chat hands back a secret and answers to that, and to nobody by name.
    /// </summary>
    [TestCase(Ann, false)]
    [TestCase(Ben, true)]
    public async Task AtTheVisitorsDoor_WhoeverIsNotSignedInHere_IsAVisitor(string person, bool onTheWeb)
    {
        var caller = new Caller(person, onTheWeb);

        var opened = await OpenAsync(caller, Guide.Name);

        Assert.That(opened.Secret, Is.Not.Null.And.Not.Empty);
        Assert.Multiple(async () =>
        {
            Assert.That(await ReadAsync(opened.SessionId, caller), Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await ReadAsync(opened.SessionId, caller with { Secret = opened.Secret }),
                Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>An operation another host can take back is a program's, so a person's call names none.</summary>
    [Test]
    public async Task AnOperation_IsAProgramsAlone()
    {
        var annWithTheKey = AnnHerself with { WithKey = true };
        string operation = Guid.NewGuid().ToString("D");

        using var hers = await SendAsync(HttpMethod.Post, "/v1/sessions", annWithTheKey, NewChat(), operation);
        using var programs = await SendAsync(HttpMethod.Post, "/v1/sessions", TheKey, NewChat(), operation);

        Assert.That((hers.StatusCode, programs.StatusCode),
            Is.EqualTo((HttpStatusCode.BadRequest, HttpStatusCode.Created)));
    }

    /// <summary>
    /// A program that puts the accounts in by hand can't open the door for visitors beside them: the key check is the
    /// one place that sees both, and it stops the start with the setting to empty.
    /// </summary>
    [Test]
    public async Task AccountsPutInByHand_WithTheVisitorsDoor_StopTheStart()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Api:ApiKey"] = Key;
        builder.Configuration["Api:Door:Identities:0"] = Guide.Name;
        builder.Services.AddApi(ApiTestHost.BareHost());
        new PlayedAccounts(Ann, "acme").AddTo(builder.Services);
        await using var app = builder.Build();

        Assert.That(() => app.UseLouisAgentKey(),
            Throws.InvalidOperationException.With.Message.Contains("Api:Door:Identities"));
    }

    /// <summary>A chat to open, as an identity when one is named.</summary>
    private static CreateSessionRequest NewChat(string? identity = null) => new(null, null, null, Identity: identity);

    /// <summary>Opens a chat for this caller, which must work.</summary>
    private async Task<SessionCreatedReply> OpenAsync(Caller caller, string? identity = null)
    {
        using var response = await SendAsync(HttpMethod.Post, "/v1/sessions", caller, NewChat(identity));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
    }

    /// <summary>What this caller gets who asks for a chat.</summary>
    private async Task<HttpStatusCode> ReadAsync(string chat, Caller caller)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/v1/sessions/{chat}", caller);
        return response.StatusCode;
    }

    /// <summary>Sends one call with what its caller brings.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, Caller caller,
        CreateSessionRequest? body = null, string? operation = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (caller.Person is not null) request.Headers.Add(CookieOf, caller.Person);
        if (caller.OnTheWeb) request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        if (caller.WithKey) request.Headers.Add("x-api-key", Key);
        if (caller.Secret is not null) request.Headers.Add(ApiHeaders.ChatSecret, caller.Secret);
        if (operation is not null) request.Headers.Add(CreateSessionRequest.OperationHeader, operation);
        if (body is not null) request.Content = JsonContent.Create(body, options: SessionJson.SnakeCase);
        return await _client.SendAsync(request);
    }

    /// <summary>Puts the person whose cookie came on the request, as the accounts' middleware does.</summary>
    private static void SignIn(IApplicationBuilder app) => app.Use((context, next) =>
    {
        if (context.Request.Headers[CookieOf].FirstOrDefault() is { } person)
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)],
                "cookie"));
        return next(context);
    });
}
