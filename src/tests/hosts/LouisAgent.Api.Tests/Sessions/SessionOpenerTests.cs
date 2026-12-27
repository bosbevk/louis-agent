using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions;
using Microsoft.AspNetCore.Http;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// Who opened a session is the signed-in person, and their tenant is what the accounts said of this request, never what
/// a sign-in says of itself.
/// </summary>
public class SessionOpenerTests
{
    /// <summary>A request with this person on it, signed in or not.</summary>
    private static DefaultHttpContext Request(bool authenticated, params Claim[] claims) => new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? "cookie" : null))
    };

    /// <summary>The opener is in the tenant the gate kept on the request.</summary>
    [Test]
    public void ASignedInPerson_IsTheOpener_WithTheRequestsTenant()
    {
        var request = Request(true, new Claim(ClaimTypes.NameIdentifier, "u1"));
        AgentKeyGate.MarkSignedIn(request, new TenantScope("one", "home", "u1"));

        Assert.That(SessionOpener.Of(request), Is.EqualTo(new SessionOpener("u1", "home")));
    }

    /// <summary>Nobody the gate took, or somebody with no id, opens nothing in a name.</summary>
    [Test]
    public void NobodySignedIn_IsNoOpener()
    {
        var withNoId = Request(true);
        AgentKeyGate.MarkSignedIn(withNoId, scope: null);

        Assert.Multiple(() =>
        {
            Assert.That(SessionOpener.Of(new DefaultHttpContext()), Is.Null);
            Assert.That(SessionOpener.Of(Request(false, new Claim(ClaimTypes.NameIdentifier, "u1"))), Is.Null);
            Assert.That(SessionOpener.Of(Request(true, new Claim(ClaimTypes.NameIdentifier, "u1"))), Is.Null,
                "a cookie the gate didn't count is nobody");
            Assert.That(SessionOpener.Of(withNoId), Is.Null, "signed in with no id is nobody");
        });
    }

    /// <summary>A claim that names a tenant counts for nothing: with no word from the accounts there is none.</summary>
    [Test]
    public void AClaimThatNamesATenant_IsNotRead()
    {
        var request = Request(true, new Claim(ClaimTypes.NameIdentifier, "u1"),
            new Claim(AccountClaims.Tenant, "home"));
        AgentKeyGate.MarkSignedIn(request, scope: null);

        Assert.That(SessionOpener.Of(request), Is.EqualTo(new SessionOpener("u1", "")));
    }
}
