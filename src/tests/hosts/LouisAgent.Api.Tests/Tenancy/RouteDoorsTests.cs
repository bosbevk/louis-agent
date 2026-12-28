using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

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
        await using var app = BuildWithAccounts(("Api:ApiKey", Key), ("Api:Door:Identities:0", Guide.Name));

        Assert.That(() => app.UseLouisAgentKey(),
            Throws.InvalidOperationException.With.Message.Contains("Api:Door:Identities"));
    }

    /// <summary>
    /// With the key check off every call is the operator's, so a host with accounts doesn't start that way, and says
    /// which setting to give. With a key set the check is on, whatever <c>Api:Auth</c> says, and it starts.
    /// </summary>
    [Test]
    public async Task AccountsWithTheKeyCheckOff_StopTheStart()
    {
        await using var open = BuildWithAccounts(("Api:ApiKey", ""), ("Api:Auth", "off"));
        await using var keyed = BuildWithAccounts(("Api:ApiKey", Key), ("Api:Auth", "off"));

        Assert.Multiple(() =>
        {
            Assert.That(() => open.UseLouisAgentKey(), Throws.InvalidOperationException
                .With.Message.Contains("has accounts").And.Message.Contains("Api:ApiKey"));
            Assert.That(() => keyed.UseLouisAgentKey(), Throws.Nothing);
        });
    }

    /// <summary>
    /// Every route says who may call it, as the table below has it, and each caller gets what the mark says: let in,
    /// told to sign in, or told of no such route in the very words of one. The operator at the customers' address is a
    /// customer like any other.
    /// </summary>
    [Test]
    public async Task EveryRoute_SaysWhoMayCallIt()
    {
        await using var walk = await RouteWalk.StartAsync();
        var marks = walk.Routes.ToDictionary(ApiTestHost.DescribeRoute, RouteAccessExtensions.CallersOf);

        var answers = new Dictionary<string, string>();
        foreach (var route in walk.Routes) answers[ApiTestHost.DescribeRoute(route)] = await AskEveryoneAsync(route);

        var wrong = answers.Where(answer => answer.Value != ExpectedOf(marks[answer.Key]))
            .Select(answer => $"{answer.Key} ({marks[answer.Key]}): {answer.Value}");
        Assert.Multiple(() =>
        {
            Assert.That(marks.Where(mark => mark.Value == RouteCallers.None).Select(mark => mark.Key), Is.Empty,
                "a route says who may call it");
            foreach (var (callers, routes) in Table)
            {
                Assert.That(marks.Where(mark => mark.Value == callers && !IsAdmins(mark.Key)).Select(mark => mark.Key),
                    Is.EquivalentTo(routes), $"{callers}");
            }

            Assert.That(marks.Where(mark => IsAdmins(mark.Key)).Select(mark => mark.Value),
                Is.Not.Empty.And.All.EqualTo(RouteCallers.Operator), "the admin's");

            Assert.That(wrong, Is.Empty, "nobody, the key, Ann, Olive, Mia and Olive as a customer");
        });

        async Task<string> AskEveryoneAsync(RouteEndpoint route)
        {
            var said = new List<string>();
            foreach (var caller in Everyone) said.Add(await walk.CallAsync(route, caller));
            return string.Join(' ', said);
        }
    }

    /// <summary>
    /// A route nobody marked is shut to all but the operator, and stops nothing: the host starts, and its log names the
    /// route and how to mark it.
    /// </summary>
    [Test]
    public async Task ARouteThatSaysNothing_AnswersTheOperatorAlone_AndIsLogged()
    {
        var log = new KeptLog();
        await using var walk = await RouteWalk.StartAsync(api => api.MapGet("/of-a-products-own", () => "hello"), log);
        var route = walk.Routes.Single(route => ApiTestHost.ReadPattern(route).EndsWith("/of-a-products-own"));

        var answers = new List<string>();
        foreach (var caller in Everyone) answers.Add(await walk.CallAsync(route, caller));

        var said = log.LinesFrom(LogLevel.Warning).Where(line => line.Contains("WithCallers")).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(string.Join(' ', answers), Is.EqualTo("401 401 404 in 404 404"));
            Assert.That(said, Has.Count.EqualTo(1));
            Assert.That(said, Has.One.Contains("GET /v1/of-a-products-own"));
        });
    }

    /// <summary>
    /// An operator's product answers only the operator: whoever else is in its tenant finds none of the agent's routes
    /// there, and the operator finds them all.
    /// </summary>
    [Test]
    public async Task AMember_GetsNothingInTheOperatorsProduct()
    {
        await using var walk = await RouteWalk.StartAsync();
        string[] work = ["POST /v1/sessions", "GET /v1/sessions/{id}", "GET /v1/model", "GET /v1/git/status",
            "GET /v1/workspace/file"];

        var answers = new List<(string Member, string Operator)>();
        foreach (var route in walk.Routes.Where(route => work.Contains(ApiTestHost.DescribeRoute(route))))
            answers.Add((await walk.CallAsync(route, Mia), await walk.CallAsync(route, Olive)));

        Assert.That(answers, Has.Count.EqualTo(work.Length).And.All.EqualTo((RouteWalk.NotThere, RouteWalk.In)));
    }

    /// <summary>
    /// What a page leaves out for a member, the API refuses them by itself: every call a hidden page or view would make
    /// is told of no such route, at the customers' address and at the operator's, and works for the operator.
    /// </summary>
    [Test]
    public async Task WhatAMembersPageLeavesOut_TheApiRefusesByItself()
    {
        await using var walk = await RouteWalk.StartAsync();
        var hidden = walk.Routes.Where(route => LeftOut.Contains(ApiTestHost.DescribeRoute(route))).ToList();

        var answers = new Dictionary<string, string>();
        foreach (var route in hidden)
        {
            var said = new List<string>();
            foreach (var caller in Members.Append(Olive)) said.Add(await walk.CallAsync(route, caller));
            answers[ApiTestHost.DescribeRoute(route)] = string.Join(' ', said);
        }

        Assert.Multiple(() =>
        {
            Assert.That(answers.Keys, Is.EquivalentTo(LeftOut), "each of them is a route of the walk");
            Assert.That(answers.Where(answer => answer.Value != "404 404 404 in"), Is.Empty,
                "a customer, a member of the operator's tenant and the operator as a customer, then the operator");
        });
    }

    /// <summary>
    /// A chat asked for by nobody, with a made-up secret or none, is answered the same whether or not it exists: sign
    /// in first.
    /// </summary>
    [TestCase(null)]
    [TestCase("a-made-up-secret")]
    public async Task AChatAskedForByNobody_IsToldToSignIn_WhetherOrNotItExists(string? secret)
    {
        await using var app = ApiTestHost.Build(Key, services: (builder, _) => PlayedTenants.AddTo(builder.Services));
        await app.StartAsync();
        _client.Dispose();
        _client = app.GetTestClient();
        _client.DefaultRequestHeaders.Host = PlayedTenants.CustomersAddress;
        string there = (await OpenAsync(TheKey)).SessionId;

        var nobody = new Caller(Secret: secret);
        using var known = await SendAsync(HttpMethod.Get, $"/v1/sessions/{there}", nobody);
        using var unknown = await SendAsync(HttpMethod.Get, "/v1/sessions/never-was", nobody);

        Assert.That((known.StatusCode, unknown.StatusCode),
            Is.EqualTo((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized)));
        Assert.That(await known.Content.ReadAsStringAsync(), Is.EqualTo(await unknown.Content.ReadAsStringAsync()));
    }

    private static readonly RouteWalk.Caller Mia = new(PlayedTenants.Mia, PlayedTenants.OperatorsAddress);
    private static readonly RouteWalk.Caller Olive = new(PlayedTenants.Olive, PlayedTenants.OperatorsAddress);

    /// <summary>
    /// The walk's callers, in the order an answer names them: nobody, the key alone, a customer, the operator, somebody
    /// else in the operator's tenant, and the operator at the customers' address.
    /// </summary>
    private static readonly RouteWalk.Caller[] Everyone =
    [
        new(null, PlayedTenants.CustomersAddress), new(null, PlayedTenants.CustomersAddress, WithKey: true),
        new(PlayedTenants.Ann, PlayedTenants.CustomersAddress), Olive, Mia,
        new(PlayedTenants.Olive, PlayedTenants.CustomersAddress)
    ];

    /// <summary>
    /// Everybody signed in who isn't the operator where they are: a customer, somebody else in the operator's tenant,
    /// and the operator at the customers' address.
    /// </summary>
    private static readonly RouteWalk.Caller[] Members =
        [.. Everyone.Where(caller => caller.Person is not null && caller != Olive)];

    /// <summary>
    /// What the pages don't draw for a member: the agents' names, the workspace's files, git, the models' profiles, a
    /// skill's decision, and the admin's overview, prompts, packs' screens, uploads, evals and budgets.
    /// </summary>
    private static readonly string[] LeftOut =
    [
        "GET /v1/identities", "GET /v1/workspace/entries", "GET /v1/workspace/file", "GET /v1/git/status", "GET /v1/git/diff",
        "POST /v1/git/stage", "POST /v1/git/unstage", "POST /v1/git/discard", "GET /v1/git/commits",
        "POST /v1/git/commits", "GET /v1/git/commits/{sha}", "GET /v1/git/branches", "GET /v1/git/branches/{**name}",
        "DELETE /v1/git/branches/{**name}", "POST /v1/git/merge", "GET /v1/llm-profiles",
        "POST /v1/sessions/{id}/skills/{name}/decide", "GET /v1/admin/overview", "GET /v1/admin/prompts",
        "POST /v1/admin/sessions/{id}/mine", "GET /v1/admin/screens", "GET /v1/admin/screens/{name}/rows",
        "GET /v1/admin/screens/{name}/rows/{id}", "PUT /v1/admin/screens/{name}/rows/{id}",
        "POST /v1/admin/screens/{name}/actions/{action}", "GET /v1/admin/imports",
        "POST /v1/admin/imports/{name}/preview", "POST /v1/admin/imports/{name}/save", "GET /v1/admin/evals",
        "POST /v1/admin/evals/{name}/runs", "GET /v1/admin/evals/{name}/runs", "GET /v1/admin/evals/runs/{id}",
        "DELETE /v1/admin/evals/runs/{id}", "POST /v1/admin/evals/runs/{id}/regrade",
        "GET /v1/admin/evals/runs/{id}/{conversation}/as-file",
        "PUT /v1/admin/evals/runs/{id}/{conversation}/{repeat:int}/{turn:int}/criteria/{criterion:int}/flip",
        "DELETE /v1/admin/evals/runs/{id}/{conversation}/{repeat:int}/{turn:int}/criteria/{criterion:int}/flip",
        "GET /v1/admin/budgets", "PUT /v1/admin/budgets/{id}", "DELETE /v1/admin/budgets/{id}",
        "GET /v1/admin/budgets/asks", "POST /v1/admin/budgets/asks/{session}/{budget}/approve",
        "POST /v1/admin/budgets/asks/{session}/{budget}/refuse"
    ];

    /// <summary>What the walk's callers get, one after the other, at a route with this mark.</summary>
    private static string ExpectedOf(RouteCallers callers) => callers switch
    {
        RouteCallers.Anyone => "in in in in in in",
        RouteCallers.SignedIn | RouteCallers.Key => "401 in in in in in",
        RouteCallers.Member | RouteCallers.Key => "401 in in in 404 in",
        RouteCallers.Member => "401 401 in in 404 in",
        RouteCallers.Operator | RouteCallers.Key => "401 in 404 in 404 404",
        RouteCallers.Key => "401 in 404 404 404 404",
        _ => "401 401 404 in 404 404"
    };

    /// <summary>Whether a route, as its method and its path, is one of the admin's.</summary>
    private static bool IsAdmins(string route) => route.Contains(" /v1/admin/");

    /// <summary>Who may call each route, the admin's aside, which are all the operator's.</summary>
    private static readonly Dictionary<RouteCallers, string[]> Table = new()
    {
        [RouteCallers.Anyone] =
        [
            "GET /health", "GET /v1/feeds", "GET /v1/feeds/{name}", "GET /v1/feeds/{name}/{id}", "GET /v1/limits",
            "GET /v1/prices", "GET /v1/rates", "GET /v1/rates/display"
        ],
        [RouteCallers.SignedIn | RouteCallers.Key] = ["ANY /v1/{**path}"],
        [RouteCallers.Member | RouteCallers.Key] =
        [
            "POST /v1/sessions", "GET /v1/sessions/{id}", "DELETE /v1/sessions/{id}", "GET /v1/sessions/{id}/work",
            "POST /v1/sessions/{id}/cancel", "POST /v1/sessions/{id}/messages", "GET /v1/sessions/{id}/approvals",
            "POST /v1/sessions/{id}/approvals/continue", "POST /v1/sessions/{id}/approvals/{requestId}/answer",
            "GET /v1/sessions/{id}/budget", "GET /v1/sessions/{id}/budget/ask",
            "POST /v1/sessions/{id}/budget/ask/go-on"
        ],
        [RouteCallers.Member] = ["GET /v1/model", "GET /v1/roles", "GET /v1/toolsets"],
        [RouteCallers.Operator] =
        [
            "GET /v1/llm-profiles", "POST /v1/sessions/{id}/skills/{name}/decide", "GET /v1/workspace/entries",
            "GET /v1/workspace/file", "GET /v1/git/status", "GET /v1/git/diff", "POST /v1/git/stage",
            "POST /v1/git/unstage", "POST /v1/git/discard", "GET /v1/git/commits", "POST /v1/git/commits",
            "GET /v1/git/commits/{sha}", "GET /v1/git/branches", "GET /v1/git/branches/{**name}",
            "DELETE /v1/git/branches/{**name}", "POST /v1/git/merge"
        ],
        [RouteCallers.Operator | RouteCallers.Key] = ["GET /v1/identities"],
        [RouteCallers.Key] =
        [
            "DELETE /v1/sessions/operations/{operation:guid}", "GET /v1/skills", "GET /v1/skills/drafts",
            "GET /v1/skills/drafts/{name}", "GET /v1/skills/{name}/snapshot", "POST /v1/skills/drafts",
            "POST /v1/skills/drafts/{name}/decide", "POST /v1/skills/reload", "POST /v1/skills/seed"
        ]
    };

    /// <summary>The API with its accounts put in by hand and these settings, not yet past the key check.</summary>
    private static WebApplication BuildWithAccounts(params (string Key, string Value)[] settings)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        foreach (var (key, value) in settings) builder.Configuration[key] = value;
        builder.Services.AddApi(ApiTestHost.BareHost());
        new PlayedAccounts(Ann, "acme").AddTo(builder.Services);
        return builder.Build();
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
