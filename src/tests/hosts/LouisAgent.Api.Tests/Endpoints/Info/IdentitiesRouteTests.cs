using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.Api.Tests.Tenancy;
using LouisAgent.Core.Delegation.Addresses.Peers;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Info;

/// <summary>
/// What <c>GET /v1/identities</c> says to whom: on a host with accounts the operator reads all of it and another
/// program, which brings the key alone, the names it may ask for; on a host without them the key reads all of it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public class IdentitiesRouteTests
{
    private const string Key = "test-key";
    private const string Address = "/v1/identities";

    /// <summary>The header that says who is signed in on a test's call.</summary>
    private const string PersonHeader = "x-test-person";

    /// <summary>An identity with a voice of its own, and one that names none.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);
    private static readonly FakeIdentity Quiet = new("quiet");

    /// <summary>The names, as every caller who gets an answer reads them, the default first.</summary>
    private static readonly string[] Names = [TestAgent.Name, Guide.Name, Quiet.Name];

    /// <summary>
    /// The key alone reads the names and which is the default, and nothing of an identity's voice or packs, whichever
    /// product's address it calls.
    /// </summary>
    [TestCase(PlayedTenants.OperatorsAddress)]
    [TestCase(PlayedTenants.CustomersAddress)]
    public async Task TheKeyAlone_ReadsTheNames_AndNoMore(string address)
    {
        await using var app = await StartAsync();

        var rows = await ReadAsync(app, person: null, withKey: true, address);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Name), Is.EqualTo(Names));
            Assert.That(rows.Select(row => row.Voice), Is.All.Null);
            Assert.That(rows.Select(row => row.Packs), Is.All.Empty);
            Assert.That(rows.Select(row => row.Default), Is.EqualTo(new[] { true, false, false }));
        });
    }

    /// <summary>The operator reads each identity's voice and packs, and a key beside them takes nothing away.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task TheOperator_ReadsTheWhole(bool withKey)
    {
        await using var app = await StartAsync();

        AssertWhole(await ReadAsync(app, PlayedTenants.Olive, withKey, PlayedTenants.OperatorsAddress));
    }

    /// <summary>To a customer, and to whoever else is in the operator's tenant, the route isn't there.</summary>
    [TestCase(PlayedTenants.Ann, PlayedTenants.CustomersAddress)]
    [TestCase(PlayedTenants.Mia, PlayedTenants.OperatorsAddress)]
    public async Task AMember_FindsNoSuchRoute(string person, string address)
    {
        await using var app = await StartAsync();

        using var answer = await AskAsync(app, person, withKey: false, address);

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>On a host without accounts there is no operator to tell apart, and the key reads the whole.</summary>
    [Test]
    public async Task WithoutAccounts_TheKeyReadsTheWhole()
    {
        await using var app = await StartAsync(withAccounts: false);

        AssertWhole(await ReadAsync(app, person: null, withKey: true, "localhost"));
    }

    /// <summary>
    /// An agent on another server finds in the names all it looks for: one that is listed may be asked, and one that
    /// isn't is refused by name.
    /// </summary>
    [Test]
    public async Task AnotherServersAgent_FindsWhomItMayAsk()
    {
        await using var app = await StartAsync();
        var peers = new PeerIdentities(new PeerHttp(app.GetTestClient(), Key), TimeProvider.System);
        var server = new Uri($"http://{PlayedTenants.CustomersAddress}/");

        string? listed = await peers.RefusalAsync("partner", server, Guide.Name);
        string? unlisted = await peers.RefusalAsync("partner", server, "bakery");

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.Null);
            Assert.That(unlisted, Does.Contain("bakery").And.Contain(Guide.Name));
        });
    }

    /// <summary>
    /// The names tell the key nothing it couldn't use: it opens a chat as each of them, and one that names none opens
    /// as the default.
    /// </summary>
    [Test]
    public async Task TheKeyAlone_OpensAChatAsEachOfThem()
    {
        await using var app = await StartAsync();
        var listed = await ReadAsync(app, person: null, withKey: true, PlayedTenants.CustomersAddress);

        var opened = new List<string?>();
        foreach (var row in listed) opened.Add(await OpenAsync(app, row.Name));

        Assert.That(opened, Is.EqualTo(Names));
        Assert.That(await OpenAsync(app, identity: null), Is.EqualTo(listed.Single(row => row.Default).Name));
    }

    /// <summary>Starts a host of three identities, with the accounts played or with none.</summary>
    private static async Task<WebApplication> StartAsync(bool withAccounts = true)
    {
        var app = ApiTestHost.Build(Key, moreIdentities: [Guide, Quiet],
            services: (builder, _) =>
            {
                if (withAccounts) PlayedTenants.AddTo(builder.Services);
            },
            beforeTheGate: app => app.Use(PlayThePerson));
        await app.StartAsync();
        return app;
    }

    /// <summary>Puts the person the call names on it, as the accounts' middleware does.</summary>
    private static Task PlayThePerson(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers[PersonHeader].FirstOrDefault() is { } person)
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)],
                "cookie"));
        return next(context);
    }

    /// <summary>Asks for the identities at this address, as this person on the web's own call or as nobody.</summary>
    private static async Task<HttpResponseMessage> AskAsync(WebApplication app, string? person, bool withKey,
        string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://{address}{Address}");
        if (person is not null)
        {
            request.Headers.Add(PersonHeader, person);
            request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        }

        if (withKey) request.Headers.Add("x-api-key", Key);
        return await app.GetTestClient().SendAsync(request);
    }

    /// <summary>The identities as this caller reads them; the call must be let in.</summary>
    private static async Task<IReadOnlyList<IdentityRow>> ReadAsync(WebApplication app, string? person, bool withKey,
        string address)
    {
        using var answer = await AskAsync(app, person, withKey, address);
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<IdentitiesReply>(InfoJson.SnakeCase))!.Identities;
    }

    /// <summary>Opens a chat with the key alone, and gives back who the API says answers it.</summary>
    private static async Task<string?> OpenAsync(WebApplication app, string? identity)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"http://{PlayedTenants.CustomersAddress}/v1/sessions");
        request.Headers.Add("x-api-key", Key);
        var chat = new CreateSessionRequest(Task: null, Run: null, Service: null, Identity: identity);
        request.Content = JsonContent.Create(chat, options: SessionJson.SnakeCase);
        using var answer = await app.GetTestClient().SendAsync(request);
        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"a chat as {identity ?? "nobody named"}");
        return (await answer.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!.Identity;
    }

    /// <summary>Holds that the rows say each identity's voice and packs.</summary>
    private static void AssertWhole(IReadOnlyList<IdentityRow> rows) => Assert.Multiple(() =>
    {
        Assert.That(rows.Select(row => row.Name), Is.EqualTo(Names));
        Assert.That(rows[1].Voice, Is.EqualTo(TestAgent.OtherVoice));
        Assert.That(rows[0].Packs, Is.Not.Empty);
        Assert.That(rows.Select(row => row.Default), Is.EqualTo(new[] { true, false, false }));
    });
}
