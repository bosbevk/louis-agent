using System.Net;
using System.Security.Claims;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Tests.Tenancy;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Sessions.Owners;

/// <summary>
/// Whom a request's work is for, read from what the key gate marked: the key by its setting's name, the account the
/// web's own call signed in, the account when both came, and no one with the key check off. Each case goes through the
/// real gate on a tiny app, with a middleware playing the accounts' cookie.
/// </summary>
public class SessionCallerPrincipalTests
{
    private const string Key = "test-key";

    /// <summary>A route under <c>/v1</c> that a person or the key may call.</summary>
    private const string KeyPath = "/v1/who";

    /// <summary>A route only the agent's key opens, as the routes other hosts call are.</summary>
    private const string HostKeyPath = "/v1/host-who";

    /// <summary>A route outside <c>/v1</c>, marked as anyone's.</summary>
    private const string OpenPath = "/who";

    /// <summary>The account the cookie names, as its tenant and its user.</summary>
    private static readonly TurnPrincipal Ann = new(PrincipalKind.Account, "tenant-1/ann");

    /// <summary>The key, named by the setting that holds it.</summary>
    private static readonly TurnPrincipal TheKey = new(PrincipalKind.SharedKey, "Api:ApiKey");

    /// <summary>What the route saw: the principal and the caller the request was read as.</summary>
    private sealed class Seen
    {
        /// <summary>Whom the request's work is for.</summary>
        public TurnPrincipal? Principal { get; set; }

        /// <summary>Whose rights the request carries.</summary>
        public SessionCaller? Caller { get; set; }
    }

    /// <summary>How a test calls: who is signed in, which headers come, and whether the key check is on.</summary>
    private sealed record Call(bool SignedIn, bool WebsHeader = false, bool WithKey = false, bool KeyCheckOff = false,
        string Path = KeyPath);

    /// <summary>Calls one route of a tiny app through the gate, and gives back its status and what it saw.</summary>
    private static async Task<(HttpStatusCode Status, Seen Seen)> CallAsync(Call call)
    {
        var seen = new Seen();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        new PlayedAccounts("ann", "tenant-1").AddTo(builder.Services);
        await using var app = builder.Build();
        app.Use((context, next) =>
        {
            if (call.SignedIn) context.User = Person();
            return next(context);
        });
        if (call.KeyCheckOff) app.UseNoKey();
        else app.UseAgentKey(Key);
        app.MapGet(KeyPath, (HttpContext context) => Record(context, seen))
            .WithCallers(RouteCallers.Member | RouteCallers.Key);
        app.MapGet(HostKeyPath, (HttpContext context) => Record(context, seen)).WithAccess(RouteAccess.HostKey);
        app.MapGet(OpenPath, (HttpContext context) => Record(context, seen)).WithCallers(RouteCallers.Anyone);
        await app.StartAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, call.Path);
        if (call.WebsHeader) request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        if (call.WithKey) request.Headers.Add("x-api-key", Key);
        using var response = await app.GetTestClient().SendAsync(request);
        await app.StopAsync();
        return (response.StatusCode, seen);
    }

    /// <summary>The person the accounts' cookie signed in; their tenant is the accounts' to say.</summary>
    private static ClaimsPrincipal Person() =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ann")], "cookie"));

    /// <summary>Keeps what the route read of its request.</summary>
    private static string Record(HttpContext context, Seen seen)
    {
        seen.Principal = SessionCaller.PrincipalOf(context);
        seen.Caller = SessionCaller.Of(context);
        return "ok";
    }

    /// <summary>A call with the key is named by the setting the key came from.</summary>
    [Test]
    public async Task TheKey_IsNamedByItsSetting()
    {
        var (status, seen) = await CallAsync(new Call(SignedIn: false, WithKey: true));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(seen.Principal, Is.EqualTo(TheKey));
        });
    }

    /// <summary>A signed-in person on the web's own call is named by their account.</summary>
    [Test]
    public async Task ASignedInPerson_OnTheWebsOwnCall_IsTheirAccount()
    {
        var (status, seen) = await CallAsync(new Call(SignedIn: true, WebsHeader: true));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(seen.Principal, Is.EqualTo(Ann));
        });
    }

    /// <summary>The key and an accepted cookie together name the person, and the rights are that person's.</summary>
    [Test]
    public async Task TheKeyAndAnAcceptedCookie_NameTheAccount_WithThePersonsRights()
    {
        var (status, seen) = await CallAsync(new Call(SignedIn: true, WebsHeader: true, WithKey: true));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(seen.Principal, Is.EqualTo(Ann));
            Assert.That(seen.Caller, Is.EqualTo(new SessionCaller(Keyed: false, "ann")));
        });
    }

    /// <summary>
    /// The cookie alone is what a cross-site form brings, so it never names an account, even beside the key.
    /// </summary>
    [Test]
    public async Task ACookieWithoutTheWebsHeader_IsNeverAnAccount()
    {
        var (status, seen) = await CallAsync(new Call(SignedIn: true, WithKey: true));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(seen.Principal, Is.EqualTo(TheKey));
        });
    }

    /// <summary>A route only the key opens never counts the cookie, so it names the key.</summary>
    [Test]
    public async Task AHostKeyRoute_NamesTheKey_EvenWithAnAcceptedCookie()
    {
        var (status, seen) = await CallAsync(new Call(SignedIn: true, WebsHeader: true, WithKey: true,
            Path: HostKeyPath));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(seen.Principal, Is.EqualTo(TheKey));
        });
    }

    /// <summary>With the key check off, whoever calls acts as the operator, and the record names no one.</summary>
    [Test]
    public async Task WithTheKeyCheckOff_NoOneIsNamed_AndTheRightsAreTheOperators()
    {
        var (status, seen) = await CallAsync(new Call(SignedIn: true, WebsHeader: true, KeyCheckOff: true));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(seen.Principal, Is.Null);
            Assert.That(seen.Caller, Is.EqualTo(SessionCaller.Operator));
        });
    }

    /// <summary>A call the gate doesn't guard, with no key and no cookie, names no one.</summary>
    [Test]
    public async Task NoKeyAndNoCookie_OnARouteTheGateDoesntGuard_NamesNoOne()
    {
        var (status, seen) = await CallAsync(new Call(SignedIn: false, Path: OpenPath));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(seen.Principal, Is.Null);
        });
    }
}
