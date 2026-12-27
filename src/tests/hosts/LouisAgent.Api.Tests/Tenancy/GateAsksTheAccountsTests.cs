using System.Net;
using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Tenancy;

/// <summary>
/// The key gate asks the host's accounts whose work a signed-in person's call is, every time, and keeps their answer on
/// the request. Somebody with no tenant is answered as if the route weren't there.
/// </summary>
public class GateAsksTheAccountsTests
{
    private const string Key = "test-key";

    /// <summary>A route a person or the key may call.</summary>
    private const string KeyPath = "/v1/whose";

    /// <summary>A route only the key opens.</summary>
    private const string HostKeyPath = "/v1/host-whose";

    /// <summary>What a call got: its status, its body, and what the accounts were asked for it.</summary>
    private sealed record Answer(HttpStatusCode Status, string Body, IReadOnlyList<PlayedAccounts.Question> Asked);

    /// <summary>The accounts' answer is the request's, and the choice asked about is the sign-in's own.</summary>
    [Test]
    public async Task TheirAnswer_IsKeptOnTheRequest_AndTheChoiceIsTheSignIns()
    {
        var answer = await CallAsync(new PlayedAccounts("ann", "acme"), chosen: "ACME");

        Assert.Multiple(() =>
        {
            Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(answer.Body, Is.EqualTo("one/acme/ann"));
            Assert.That(answer.Asked,
                Is.EqualTo(new[] { new PlayedAccounts.Question(PlayedAccounts.Product, "ann", "ACME") }));
        });
    }

    /// <summary>
    /// In no tenant, a person is answered as at a route that doesn't exist, body and all, and the key beside them opens
    /// nothing.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task InNoTenant_TheAnswerIsThatOfNoSuchRoute(bool withKey)
    {
        var accounts = new PlayedAccounts("ann", tenant: null);

        var refused = await CallAsync(accounts, withKey: withKey);

        Assert.Multiple(() =>
        {
            Assert.That(refused.Status, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(refused.Body, Does.Contain($"This API has no route {KeyPath}."));
            Assert.That(refused.Asked, Has.Count.EqualTo(1));
        });
    }

    /// <summary>With the key as well, a person's call is still their own work, in their own tenant.</summary>
    [Test]
    public async Task WithTheKey_ACallIsStillThePersonsWork()
    {
        var answer = await CallAsync(new PlayedAccounts("ann", "acme"), withKey: true);

        Assert.That((answer.Status, answer.Body), Is.EqualTo((HttpStatusCode.OK, "one/acme/ann")));
    }

    /// <summary>
    /// A route only the key opens asks nothing about the person, and isn't there for whoever is signed in.
    /// </summary>
    [Test]
    public async Task ARouteForTheKeyAlone_AsksNothing()
    {
        var answer = await CallAsync(new PlayedAccounts("ann", "acme"), path: HostKeyPath);

        Assert.That((answer.Status, answer.Asked.Count), Is.EqualTo((HttpStatusCode.NotFound, 0)));
    }

    /// <summary>Calls a route of a tiny app through the gate, as Ann on the web's own call.</summary>
    private static async Task<Answer> CallAsync(PlayedAccounts accounts, string? chosen = null, bool withKey = false,
        string path = KeyPath)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        accounts.AddTo(builder.Services);
        await using var app = builder.Build();
        app.Use((context, next) =>
        {
            SignAnnIn(context, chosen);
            return next(context);
        });
        app.UseAgentKey(Key);
        app.MapGet(KeyPath, Describe).WithCallers(RouteCallers.Member | RouteCallers.Key);
        app.MapGet(HostKeyPath, Describe).WithAccess(RouteAccess.HostKey);
        await app.StartAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        if (withKey) request.Headers.Add("x-api-key", Key);
        using var response = await app.GetTestClient().SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        await app.StopAsync();
        return new Answer(response.StatusCode, body, accounts.Asked);
    }

    /// <summary>Puts Ann's sign-in on the request with its notes, as the accounts' middleware does.</summary>
    private static void SignAnnIn(HttpContext context, string? chosen)
    {
        var ann = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ann")], "cookie"));
        var notes = new AuthenticationProperties();
        if (chosen is not null) notes.SetString(SignInNotes.Tenant, chosen);
        context.User = ann;
        context.Features.Set<IAuthenticateResultFeature>(new SignIn
        {
            AuthenticateResult = AuthenticateResult.Success(new AuthenticationTicket(ann, notes, "cookie"))
        });
    }

    /// <summary>Whose work the request is, in words.</summary>
    private static string Describe(HttpContext context) => AgentKeyGate.ScopeOf(context) is { } scope
        ? $"{scope.Product}/{scope.Tenant}/{scope.Person}"
        : "nobody's";

    /// <summary>What the sign-in left on the request.</summary>
    private sealed class SignIn : IAuthenticateResultFeature
    {
        /// <summary>The person and their notes.</summary>
        public AuthenticateResult? AuthenticateResult { get; set; }
    }
}
