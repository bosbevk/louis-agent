using System.Net;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Pages;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Accounts.Tests.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Pages;

/// <summary>
/// The profile draws the signed-in person's sections, and sends a guest to sign in with the way back.
/// </summary>
public class ProfilePageTests
{
    /// <summary>
    /// What the profile's sections read, each at rest: no passkeys yet, two-factor off, no providers set up.
    /// </summary>
    private static HttpResponseMessage Empty(HttpRequestMessage request)
    {
        string path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/passkeys", StringComparison.Ordinal))
            return AccountTestContext.Reply(HttpStatusCode.OK, """{"passkeys":[]}""");
        if (path.EndsWith("/2fa", StringComparison.Ordinal))
            return AccountTestContext.Reply(HttpStatusCode.OK,
                """{"sharedKey":"KEY","recoveryCodesLeft":0,"isTwoFactorEnabled":false,"isMachineRemembered":false}""");
        if (path.EndsWith("/tenants", StringComparison.Ordinal))
            return AccountTestContext.Reply(HttpStatusCode.OK, """{"tenants":[]}""");
        return AccountTestContext.Reply(HttpStatusCode.OK, """{"providers":[]}""");
    }

    /// <summary>Signed in as Ann, in the first of these tenants, over this tab's storage.</summary>
    private static (BunitContext Context, IRenderedComponent<ProfilePage> Page) ProfileOf(TabStorage tab,
        params string[] tenants)
    {
        string own = string.Join(',', tenants.Select((name, at) =>
            $$"""{"id":"{{name}}","name":"{{name}}","chosen":{{(at == 0 ? "true" : "false")}}}"""));
        var (ctx, _) = AccountTestContext.New(request => request.RequestUri!.AbsolutePath switch
        {
            "/account/me" => AccountTestContext.Reply(HttpStatusCode.OK, AccountTestContext.Ann),
            "/account/tenants" => AccountTestContext.Reply(HttpStatusCode.OK, $$"""{"tenants":[{{own}}]}"""),
            _ => Empty(request)
        });
        ctx.Services.AddSingleton(new TenantChangeNote(tab));
        var page = ctx.Render<ProfilePage>();
        page.WaitForState(() => page.FindAll(".form-section").Count > 0);
        return (ctx, page);
    }

    [Test]
    public void WithSeveral_ItNamesTheOneTheyUse_AndOffersTheSwitch()
    {
        var (ctx, cut) = ProfileOf(new TabStorage(), "Wobbly Teapot House", "Jelly Lighthouse Lodge");
        using var __ = ctx;

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("You&#x27;re using Wobbly Teapot House").Or
                .Contain("You're using Wobbly Teapot House"));
            Assert.That(cut.FindAll("a[href=choose]").Select(link => link.TextContent),
                Is.EqualTo(new[] { "Switch" }));
        });
    }

    [Test]
    public void WithOnlyOne_ItOffersNoSwitch()
    {
        var (ctx, cut) = ProfileOf(new TabStorage(), "Wobbly Teapot House");
        using var __ = ctx;

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("a[href=choose]"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Wobbly Teapot House"));
        });
    }

    [Test]
    public async Task SigningOut_ForgetsTheTabsNote()
    {
        var tab = new TabStorage();
        tab.Kept["louis-agent.tenant-change"] = "switched";
        var (ctx, cut) = ProfileOf(tab, "Wobbly Teapot House");
        using var __ = ctx;

        await cut.FindAll("button").Single(b => b.TextContent == "Sign out").ClickAsync();

        Assert.That(tab.Kept, Is.Empty);
    }

    [Test]
    public void ASignedInPerson_SeesEverySection()
    {
        var (ctx, _) = AccountTestContext.New(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal)
                ? AccountTestContext.Reply(HttpStatusCode.OK, AccountTestContext.Ann)
                : Empty(request));
        using var __ = ctx;

        var cut = ctx.Render<ProfilePage>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Your profile"));
            Assert.That(cut.FindAll(".form-section"), Has.Count.EqualTo(8),
                "name, email, password, logins, passkeys, two-factor, delete, and the way out");
            Assert.That(cut.FindAll("button").Last().TextContent, Is.EqualTo("Sign out"));
        });
    }

    [Test]
    public void AGuest_IsSentToSignIn_WithTheWayBack()
    {
        var (ctx, _) = AccountTestContext.New(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal)
                ? AccountTestContext.Reply(HttpStatusCode.Unauthorized)
                : Empty(request));
        using var __ = ctx;
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();

        var cut = ctx.Render<ProfilePage>();

        cut.WaitForAssertion(() => Assert.That(navigation.Uri, Is.EqualTo("http://localhost/login?returnUrl=profile")));
    }
}
