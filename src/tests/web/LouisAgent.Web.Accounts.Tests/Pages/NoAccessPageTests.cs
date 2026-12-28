using System.Net;
using Bunit.TestDoubles;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Accounts.Tests.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Pages;

/// <summary>
/// The page for somebody signed in who has no access here says who to ask and which email they signed in with, and
/// names no tenant. "Try again" reads their tenants afresh.
/// </summary>
public class NoAccessPageTests
{
    private const string Nobodys =
        """{"userId":"1","email":"ann@x.test","displayName":"Ann","emailConfirmed":true,"logins":[],"hasPassword":true}""";

    private const string None = """{"tenants":[]}""";

    private const string One = """{"tenants":[{"id":"w","name":"Wobbly Teapot House","chosen":false}]}""";

    private const string Two =
        """{"tenants":[{"id":"w","name":"Wobbly Teapot House","chosen":false},{"id":"j","name":"Jelly Lighthouse Lodge","chosen":false}]}""";

    [Test]
    public void NoAccess_NamesNoTenant()
    {
        var (ctx, handler, _) = At(Nobodys, None);
        using var __ = ctx;

        var cut = Drawn(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent,
                Is.EqualTo("You're signed in, but you don't have access to this yet"));
            Assert.That(cut.Find(".page-head p").TextContent,
                Is.EqualTo("Ask the person who invited you, or whoever runs it for you."));
            Assert.That(cut.Find("span.muted").TextContent,
                Is.EqualTo("You signed in as ann@x.test. Give them this email."));
            Assert.That(cut.Find("strong").TextContent, Is.EqualTo("ann@x.test"));
            Assert.That(cut.FindAll("button").Select(b => b.TextContent),
                Is.EqualTo(new[] { "Sign out and use another account", "Try again" }));
            Assert.That(handler.Requests.Select(r => r.Url), Has.None.Contains("account/tenant"));
        });
    }

    [Test]
    public async Task TryingAgain_WithStillNone_SaysSo()
    {
        var (ctx, _, navigation) = At(Nobodys, None);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await TryAgain(cut);

        Assert.Multiple(() =>
        {
            var notice = cut.Find(".form-notice");
            Assert.That(notice.TextContent.Trim(), Is.EqualTo("Still no access."));
            Assert.That(notice.GetAttribute("role"), Is.EqualTo("status"));
            Assert.That(navigation.Uri, Is.EqualTo("http://localhost/no-access"));
        });
    }

    [Test]
    public async Task OneGivenMeanwhile_GoesStraightIn()
    {
        var (ctx, handler, navigation) = At(Nobodys, One);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await TryAgain(cut);

        Assert.Multiple(() =>
        {
            Assert.That(navigation.Uri, Is.EqualTo("http://localhost/"));
            Assert.That(handler.Requests.Where(r => r.Method == HttpMethod.Put).Select(r => r.Body),
                Is.EqualTo(new[] { """{"id":"w"}""" }));
            Assert.That(((BunitNavigationManager)navigation).History.First().Options.ForceLoad, Is.True);
        });
    }

    [Test]
    public async Task SeveralGivenMeanwhile_GoToTheChooser()
    {
        var (ctx, _, navigation) = At(Nobodys, Two);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await TryAgain(cut);

        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/choose"));
    }

    [Test]
    public async Task AFailedTry_IsSaid_AndBothButtonsWorkAgain()
    {
        var (ctx, _, _) = At(Nobodys, tenants: null);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await TryAgain(cut);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".form-notice.is-error").TextContent.Trim(),
                Is.EqualTo("Something went wrong. Try again in a moment."));
            Assert.That(cut.FindAll("button[disabled]"), Is.Empty);
            Assert.That(cut.FindAll("button").Select(b => b.TextContent), Has.One.EqualTo("Try again"));
        });
    }

    [Test]
    public void SigningOut_GoesToTheSignInPage()
    {
        var (ctx, handler, navigation) = At(Nobodys, None);
        using var __ = ctx;
        var cut = Drawn(ctx);

        cut.FindAll("button").Single(b => b.TextContent == "Sign out and use another account").Click();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Select(r => r.Url), Has.One.EndsWith("account/logout"));
            Assert.That(navigation.Uri, Is.EqualTo("http://localhost/login"));
            Assert.That(((BunitNavigationManager)navigation).History.First().Options.ForceLoad, Is.True);
        });
    }

    /// <summary>The next person on this tab hears nothing of this one's.</summary>
    [Test]
    public async Task SigningOut_ForgetsTheTabsNote()
    {
        var tab = new TabStorage();
        tab.Kept["louis-agent.tenant-change"] = "by-itself";
        var (ctx, _, _) = At(Nobodys, None, tab);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await cut.FindAll("button").Single(b => b.TextContent == "Sign out and use another account").ClickAsync();

        Assert.That(tab.Kept, Is.Empty);
    }

    [Test]
    public void SomeoneWhoHasAccess_IsSentHome()
    {
        var (ctx, _, navigation) = At(AccountTestContext.Ann, One);
        using var __ = ctx;

        Sent(ctx, navigation);

        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/"));
    }

    [Test]
    public void AGuest_GoesToSignIn()
    {
        var (ctx, _) = AccountTestContext.New(HttpStatusCode.Unauthorized);
        using var __ = ctx;
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();

        Sent(ctx, navigation);

        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/login?returnUrl=no-access"));
    }

    /// <summary>A signed-in person on the page, whose tenants are these, or whose list fails.</summary>
    private static (BunitContext Context, StubHandler Handler, NavigationManager Navigation) At(string me,
        string? tenants, TabStorage? tab = null)
    {
        var (ctx, handler) = AccountTestContext.New(request =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/account/me", StringComparison.Ordinal))
                return AccountTestContext.Reply(HttpStatusCode.OK, me);
            if (!path.EndsWith("/account/tenants", StringComparison.Ordinal))
                return AccountTestContext.Reply(HttpStatusCode.OK, """{"providers":[]}""");
            return tenants is null
                ? AccountTestContext.Reply(HttpStatusCode.InternalServerError)
                : AccountTestContext.Reply(HttpStatusCode.OK, tenants);
        });
        ctx.Services.AddSingleton(new TenantChangeNote(tab ?? new TabStorage()));
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(NoAccessPage.Address);
        return (ctx, handler, navigation);
    }

    private static IRenderedComponent<NoAccessPage> Drawn(BunitContext ctx)
    {
        var cut = ctx.Render<NoAccessPage>();
        cut.WaitForState(() => cut.FindAll("button").Count == 2);
        return cut;
    }

    /// <summary>The page drawn, once it has sent the person somewhere else.</summary>
    private static void Sent(BunitContext ctx, NavigationManager navigation)
    {
        string asked = navigation.Uri;
        var cut = ctx.Render<NoAccessPage>();
        cut.WaitForState(() => navigation.Uri != asked);
    }

    private static Task TryAgain(IRenderedComponent<NoAccessPage> cut) =>
        cut.FindAll("button").Single(b => b.TextContent == "Try again").ClickAsync();
}
