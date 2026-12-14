using System.Security.Claims;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Routing.Access;

/// <summary>
/// What the key gate marks on a request it lets through, which is all the record reads of who called: the key, the
/// person the web's own call signed in, the key check being off. Who is signed in is played by a middleware.
/// </summary>
public class AgentKeyGateMarksTests
{
    private const string Key = "test-key";

    /// <summary>The marks a route read of its request.</summary>
    private sealed record Marks(bool Keyed, bool SignedIn, bool OpenMode);

    /// <summary>Calls one route under <c>/v1</c> through the gate, and gives back the marks it saw.</summary>
    private static async Task<Marks?> MarksOfAsync(bool keyCheckOff, bool withKey = false, bool signedIn = false,
        bool websHeader = false)
    {
        Marks? seen = null;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();
        app.Use((context, next) =>
        {
            if (signedIn)
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ann")],
                    "cookie"));
            return next(context);
        });
        if (keyCheckOff) app.UseNoKey();
        else app.UseAgentKey(Key);
        app.MapGet("/v1/ping", (HttpContext context) =>
        {
            seen = new Marks(AgentKeyGate.IsKeyed(context), AgentKeyGate.IsSignedIn(context),
                AgentKeyGate.IsOpenMode(context));
            return "pong";
        });
        await app.StartAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/v1/ping");
        if (withKey) request.Headers.Add("x-api-key", Key);
        if (websHeader) request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        using var _ = await app.GetTestClient().SendAsync(request);
        await app.StopAsync();
        return seen;
    }

    /// <summary>
    /// With the key check off a request is marked open mode, apart from the key, which it still counts as.
    /// </summary>
    [Test]
    public async Task WithTheKeyCheckOff_ARequestIsMarkedOpenMode() =>
        Assert.That(await MarksOfAsync(keyCheckOff: true),
            Is.EqualTo(new Marks(Keyed: true, SignedIn: false, OpenMode: true)));

    /// <summary>A request that brought the real key is never marked open mode.</summary>
    [Test]
    public async Task TheRealKey_IsNeverMarkedOpenMode() =>
        Assert.That(await MarksOfAsync(keyCheckOff: false, withKey: true),
            Is.EqualTo(new Marks(Keyed: true, SignedIn: false, OpenMode: false)));

    /// <summary>The cookie is weighed even when the key came, so both are marked.</summary>
    [Test]
    public async Task TheKeyAndAnAcceptedCookie_AreBothMarked() =>
        Assert.That(await MarksOfAsync(keyCheckOff: false, withKey: true, signedIn: true, websHeader: true),
            Is.EqualTo(new Marks(Keyed: true, SignedIn: true, OpenMode: false)));

    /// <summary>The cookie without the web's header is not marked, though the key lets the call through.</summary>
    [Test]
    public async Task ACookieWithoutTheWebsHeader_IsNotMarked() =>
        Assert.That(await MarksOfAsync(keyCheckOff: false, withKey: true, signedIn: true),
            Is.EqualTo(new Marks(Keyed: true, SignedIn: false, OpenMode: false)));
}
