using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Products;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Tests.Config;

/// <summary>
/// The sign-in cookie's product: written as the cookie is made, and asked for before Identity's own check, which runs
/// for every sign-in that belongs here.
/// </summary>
public class SignInProductTests
{
    private static readonly AuthenticationScheme Scheme = new("sign-in", null, typeof(CookieAuthenticationHandler));

    /// <summary>A sign-in notes the product it is made at, and keeps the notes it had.</summary>
    [Test]
    public async Task ASignIn_NotesItsProduct_AndKeepsTheRest()
    {
        var notes = new AuthenticationProperties();
        notes.SetString(SignInNotes.Tenant, "acme");
        var context = new CookieSigningInContext(RequestAt("one", new SignOuts()), Scheme,
            new CookieAuthenticationOptions(), new ClaimsPrincipal(), notes, new CookieOptions());

        await Configured(_ => Task.CompletedTask).Events.OnSigningIn(context);

        Assert.That((notes.GetString(SignInNotes.Product), notes.GetString(SignInNotes.Tenant)),
            Is.EqualTo(("one", "acme")));
    }

    /// <summary>
    /// At its own product Identity decides; at another, at an address of none, and with no note at all, the sign-in is
    /// refused and ended without asking further.
    /// </summary>
    [TestCase("one", "one", true)]
    [TestCase("two", "one", false)]
    [TestCase("ONE", "one", false)]
    [TestCase(null, "one", false)]
    [TestCase("", "", false)]
    [TestCase(null, "", false)]
    public async Task ASignIn_IsTakenOnlyAtTheProductItNames(string? noted, string reached, bool taken)
    {
        int asked = 0;
        var signOuts = new SignOuts();
        var notes = new AuthenticationProperties();
        if (noted is not null) notes.SetString(SignInNotes.Product, noted);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(), notes, Scheme.Name);
        var context = new CookieValidatePrincipalContext(RequestAt(reached, signOuts), Scheme,
            new CookieAuthenticationOptions(), ticket);

        await Configured(_ => Task.FromResult(asked++)).Events.OnValidatePrincipal(context);

        Assert.Multiple(() =>
        {
            Assert.That(context.Principal is not null, Is.EqualTo(taken));
            Assert.That(asked, Is.EqualTo(taken ? 1 : 0), "Identity's own check");
            Assert.That(signOuts.Schemes, Is.EqualTo(taken ? [] : new[] { Scheme.Name }));
        });
    }

    /// <summary>The cookie's options as the accounts set them, over this check of Identity's.</summary>
    private static CookieAuthenticationOptions Configured(Func<CookieValidatePrincipalContext, Task> identitysCheck)
    {
        var cookie = new CookieAuthenticationOptions();
        cookie.Events.OnValidatePrincipal = identitysCheck;
        AccountCookies.Configure(cookie);
        return cookie;
    }

    /// <summary>A request that reached this product; none when it is empty.</summary>
    private static DefaultHttpContext RequestAt(string product, SignOuts signOuts)
    {
        var current = new CurrentProduct();
        if (product.Length > 0) current.Set(product, new ProductOptions());
        var services = new ServiceCollection().AddSingleton(current).AddSingleton<IAuthenticationService>(signOuts);
        return new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
    }

    /// <summary>Notes which sign-ins were ended; nothing else of it is asked for.</summary>
    private sealed class SignOuts : IAuthenticationService
    {
        /// <summary>The schemes signed out of, in order.</summary>
        public List<string?> Schemes { get; } = [];

        /// <summary>Notes the scheme.</summary>
        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        {
            Schemes.Add(scheme);
            return Task.CompletedTask;
        }

        /// <summary>Never asked.</summary>
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) =>
            throw new NotSupportedException();

        /// <summary>Never asked.</summary>
        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) =>
            throw new NotSupportedException();

        /// <summary>Never asked.</summary>
        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) =>
            throw new NotSupportedException();

        /// <summary>Never asked.</summary>
        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal,
            AuthenticationProperties? properties) => throw new NotSupportedException();
    }
}
