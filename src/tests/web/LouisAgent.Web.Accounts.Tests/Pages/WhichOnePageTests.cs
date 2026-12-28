using System.Net;
using Bunit.TestDoubles;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Accounts.Tests.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Pages;

/// <summary>
/// "Which home or company?" lists only what the API says is the person's own, by name, with nothing picked, and one
/// press picks one. With one they go straight in, and with none to the page that says they have no access.
/// </summary>
public class WhichOnePageTests
{
    private const string Two =
        """{"tenants":[{"id":"w","name":"wobbly Teapot House","chosen":false},{"id":"j","name":"Jelly Lighthouse Lodge","chosen":false}]}""";

    private const string Here =
        """{"tenants":[{"id":"w","name":"Wobbly Teapot House","chosen":true},{"id":"j","name":"Jelly Lighthouse Lodge","chosen":false}]}""";

    private const string Wobbly = """{"tenants":[{"id":"w","name":"Wobbly Teapot House","chosen":false}]}""";

    private const string None = """{"tenants":[]}""";

    [Test]
    public void ShowsOnlyMyOwn()
    {
        var (ctx, handler, _) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Two));
        using var __ = ctx;

        var cut = Drawn(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(Names(cut), Is.EqualTo(new[] { "Jelly Lighthouse Lodge", "wobbly Teapot House" }));
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Which home or company?"));
            Assert.That(cut.FindAll("[aria-current]"), Is.Empty);
            Assert.That(cut.FindAll("button.row-link .row-link-body > span:not(.row-link-heading)"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("This also changes your other open tabs."));
            Assert.That(cut.Markup, Does.Contain("You signed in as ann@x.test."));
            Assert.That(handler.Requests.Select(r => r.Method), Has.All.EqualTo(HttpMethod.Get));
        });
    }

    [Test]
    public void WithOnlyOne_GoesStraightIn_AndShowsNoRow()
    {
        var (ctx, handler, navigation) = At("choose?returnUrl=%2Fgesels",
            _ => AccountTestContext.Reply(HttpStatusCode.OK, Wobbly));
        using var __ = ctx;

        var cut = Sent(ctx, navigation);

        Assert.Multiple(() =>
        {
            Assert.That(navigation.Uri, Is.EqualTo("http://localhost/gesels"));
            Assert.That(Picked(handler), Is.EqualTo(new[] { """{"id":"w"}""" }));
            Assert.That(cut.FindAll("button.row-link"), Is.Empty);
        });
    }

    [Test]
    public void TheOnlyOne_ThatDidNotOpen_IsShownToTryAgain()
    {
        var (ctx, _, _) = At("choose", request => request.Method == HttpMethod.Put
            ? AccountTestContext.Reply(HttpStatusCode.InternalServerError)
            : AccountTestContext.Reply(HttpStatusCode.OK, Wobbly));
        using var __ = ctx;

        var cut = ctx.Render<WhichOnePage>();
        cut.WaitForState(() => cut.FindAll(".form-notice").Count > 0);

        Assert.Multiple(() =>
        {
            Assert.That(Names(cut), Is.EqualTo(new[] { "Wobbly Teapot House" }));
            Assert.That(cut.Find(".form-notice.is-error").TextContent.Trim(),
                Is.EqualTo("Something went wrong. Try again in a moment."));
            Assert.That(cut.FindAll("button.row-link[disabled]"), Is.Empty);
        });
    }

    [Test]
    public void WithNone_GoesToNoAccess()
    {
        var (ctx, _, navigation) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, None));
        using var __ = ctx;

        Sent(ctx, navigation);

        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/no-access"));
    }

    [TestCase("%2Fgesels", "http://localhost/gesels")]
    [TestCase("%2F%2Fevil.test", "http://localhost/")]
    // Signing in from here names this page as the way back, which would keep them on it.
    [TestCase("choose", "http://localhost/")]
    public void APick_ChoosesIt_AndLandsFresh_OnOneOfOurPages(string returnUrl, string landsOn)
    {
        var (ctx, handler, navigation) = At($"choose?returnUrl={returnUrl}",
            _ => AccountTestContext.Reply(HttpStatusCode.OK, Two));
        using var __ = ctx;
        var cut = Drawn(ctx);

        cut.Find("button.row-link").Click();

        Assert.Multiple(() =>
        {
            Assert.That(Picked(handler), Is.EqualTo(new[] { """{"id":"j"}""" }));
            Assert.That(navigation.Uri, Is.EqualTo(landsOn));
            Assert.That(((BunitNavigationManager)navigation).History.First().Options.ForceLoad, Is.True);
        });
    }

    [Test]
    public async Task WhileItOpens_AllRowsAreOff_AndTheTappedOneSaysSo()
    {
        var held = new TaskCompletionSource<HttpResponseMessage>();
        var (ctx, _) = AccountTestContext.New(HttpStatusCode.OK);
        using var __ = ctx;
        ctx.Services.AddSingleton(new AccountApi(new HttpClient(new HeldPick(Two, held.Task))
        { BaseAddress = new Uri("http://localhost/") }));
        var cut = Drawn(ctx);

        var pick = cut.Find("button.row-link").ClickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("button.row-link[disabled]"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll("button.row-link")[0].TextContent, Does.Contain("Opening…"));
            Assert.That(cut.FindAll("button.row-link")[1].TextContent, Does.Not.Contain("Opening…"));
        });
        held.SetResult(AccountTestContext.Reply(HttpStatusCode.NoContent));
        await pick;
    }

    [Test]
    public async Task OneTakenAwayMeanwhile_IsSaid_AndTheFirstRowLeftTakesTheFocus()
    {
        bool isGone = false;
        var (ctx, handler, _) = At("choose", request =>
        {
            if (request.Method != HttpMethod.Put)
                return AccountTestContext.Reply(HttpStatusCode.OK, isGone ? Wobbly : Two);
            isGone = true;
            return AccountTestContext.Reply(HttpStatusCode.NotFound);
        });
        using var __ = ctx;
        var cut = Drawn(ctx);

        await cut.Find("button.row-link").ClickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Names(cut), Is.EqualTo(new[] { "Wobbly Teapot House" }));
            Assert.That(cut.Find(".form-notice.is-error").TextContent.Trim(),
                Is.EqualTo("You can't use that one any more."));
            Assert.That(Picked(handler), Has.Count.EqualTo(1), "the one left is not picked for them");
            Assert.That(ctx.JSInterop.Invocations.Count(i => i.Identifier.EndsWith("focus", StringComparison.Ordinal)),
                Is.EqualTo(1));
        });
    }

    [Test]
    public async Task TheLastOneTakenAway_GoesToNoAccess()
    {
        bool isGone = false;
        var (ctx, _, navigation) = At("choose", request =>
        {
            if (request.Method != HttpMethod.Put)
                return AccountTestContext.Reply(HttpStatusCode.OK, isGone ? None : Two);
            isGone = true;
            return AccountTestContext.Reply(HttpStatusCode.NotFound);
        });
        using var __ = ctx;
        var cut = Drawn(ctx);

        await cut.Find("button.row-link").ClickAsync();

        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/no-access"));
    }

    [Test]
    public void AFailedPick_IsSaid_AndTheRowsWorkAgain()
    {
        var (ctx, _, _) = At("choose", request => request.Method == HttpMethod.Put
            ? AccountTestContext.Reply(HttpStatusCode.InternalServerError)
            : AccountTestContext.Reply(HttpStatusCode.OK, Two));
        using var __ = ctx;
        var cut = Drawn(ctx);

        cut.Find("button.row-link").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".form-notice.is-error").TextContent.Trim(),
                Is.EqualTo("Something went wrong. Try again in a moment."));
            Assert.That(cut.FindAll("button.row-link"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll("button.row-link[disabled]"), Is.Empty);
        });
    }

    [Test]
    public void OnASwitch_TheOneTheyAreInSaysSo_AndPickingItChangesNothing()
    {
        var (ctx, handler, navigation) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Here));
        using var __ = ctx;
        var cut = Drawn(ctx);
        var current = cut.Find("button[aria-current=true]");

        Assert.Multiple(() =>
        {
            Assert.That(current.TextContent, Does.Contain("Wobbly Teapot House").And.Contain("You're here now"));
            Assert.That(cut.Markup, Does.Contain("This also changes your other open tabs."));
        });
        current.Click();

        Assert.Multiple(() =>
        {
            Assert.That(navigation.Uri, Is.EqualTo("http://localhost/"));
            Assert.That(Picked(handler), Is.Empty);
        });
    }

    [Test]
    public void AGuest_GoesToSignIn()
    {
        var (ctx, _) = AccountTestContext.New(HttpStatusCode.Unauthorized);
        using var __ = ctx;
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();

        Sent(ctx, navigation);

        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/login?returnUrl=choose"));
    }

    [Test]
    public void SigningOut_GoesToTheSignInPage()
    {
        var (ctx, handler, navigation) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Two));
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

    /// <summary>After a change that happened by itself the page says so, and picks none of several.</summary>
    [Test]
    public void AfterAChangeByItself_ItSaysOneIsGone_AndTheFirstRowTakesTheFocus()
    {
        var tab = Noted("by-itself");
        var (ctx, handler, _) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Two), tab);
        using var __ = ctx;

        var cut = Drawn(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".form-notice.is-error").Select(notice => notice.TextContent.Trim()),
                Is.EqualTo(new[] { "You can't use that one any more." }));
            Assert.That(Picked(handler), Is.Empty);
            Assert.That(ctx.JSInterop.Invocations.Count(i => i.Identifier.EndsWith("focus", StringComparison.Ordinal)),
                Is.EqualTo(1));
        });
    }

    /// <summary>With one left the server makes the choice, and what happened is still there for the next page.</summary>
    [Test]
    public void AfterAChangeByItself_WithOneLeft_ItIsChosen_AndTheNoteStays()
    {
        var tab = Noted("by-itself");
        var (ctx, handler, navigation) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Wobbly), tab);
        using var __ = ctx;

        Sent(ctx, navigation);

        Assert.Multiple(() =>
        {
            Assert.That(Picked(handler), Is.EqualTo(new[] { """{"id":"w"}""" }));
            Assert.That(tab.Kept.Values, Is.EqualTo(new[] { "by-itself" }));
        });
    }

    [Test]
    public void AfterAChangeByItself_WithNoneLeft_GoesToNoAccess()
    {
        var (ctx, _, navigation) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, None),
            Noted("by-itself"));
        using var __ = ctx;

        Sent(ctx, navigation);

        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/no-access"));
    }

    [Test]
    public async Task ASwitch_LeavesItsNote_ForThePageItLandsOn()
    {
        var tab = new TabStorage();
        var (ctx, _, _) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Here), tab);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await cut.Find("button.row-link").ClickAsync();

        Assert.That(tab.Kept.Values, Is.EqualTo(new[] { "switched" }));
    }

    [Test]
    public async Task APick_WithNoneChosenBefore_LeavesNoNote()
    {
        var tab = new TabStorage();
        var (ctx, _, _) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Two), tab);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await cut.Find("button.row-link").ClickAsync();

        Assert.That(tab.Kept, Is.Empty);
    }

    [Test]
    public async Task SigningOut_ForgetsTheTabsNote()
    {
        var tab = Noted("by-itself");
        var (ctx, _, _) = At("choose", _ => AccountTestContext.Reply(HttpStatusCode.OK, Two), tab);
        using var __ = ctx;
        var cut = Drawn(ctx);

        await cut.FindAll("button").Single(b => b.TextContent == "Sign out and use another account").ClickAsync();

        Assert.That(tab.Kept, Is.Empty);
    }

    /// <summary>A tab an earlier page left this note in.</summary>
    private static TabStorage Noted(string change)
    {
        var tab = new TabStorage();
        tab.Kept["louis-agent.tenant-change"] = change;
        return tab;
    }

    /// <summary>A signed-in Ann at this address, the tenants' routes answered by <paramref name="tenants"/>.</summary>
    private static (BunitContext Context, StubHandler Handler, NavigationManager Navigation) At(string address,
        Func<HttpRequestMessage, HttpResponseMessage> tenants, TabStorage? tab = null)
    {
        var (ctx, handler) = AccountTestContext.New(request =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/account/me", StringComparison.Ordinal))
                return AccountTestContext.Reply(HttpStatusCode.OK, AccountTestContext.Ann);
            return path.Contains("/account/tenant", StringComparison.Ordinal)
                ? tenants(request)
                : AccountTestContext.Reply(HttpStatusCode.OK, """{"providers":[]}""");
        });
        ctx.Services.AddSingleton(new TenantChangeNote(tab ?? new TabStorage()));
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(address);
        return (ctx, handler, navigation);
    }

    private static IRenderedComponent<WhichOnePage> Drawn(BunitContext ctx)
    {
        var cut = ctx.Render<WhichOnePage>();
        cut.WaitForState(() => cut.FindAll("button.row-link").Count > 0);
        return cut;
    }

    /// <summary>The page drawn, once it has sent the person somewhere else.</summary>
    private static IRenderedComponent<WhichOnePage> Sent(BunitContext ctx, NavigationManager navigation)
    {
        string asked = navigation.Uri;
        var cut = ctx.Render<WhichOnePage>();
        cut.WaitForState(() => navigation.Uri != asked);
        return cut;
    }

    private static IEnumerable<string> Names(IRenderedComponent<WhichOnePage> cut) =>
        cut.FindAll(".row-link-heading").Select(heading => heading.TextContent);

    private static IReadOnlyList<string?> Picked(StubHandler handler) =>
        [.. handler.Requests.Where(r => r.Method == HttpMethod.Put).Select(r => r.Body)];

    /// <summary>A signed-in person whose pick waits for the test to answer it.</summary>
    private sealed class HeldPick(string tenants, Task<HttpResponseMessage> pick) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Put) return pick;
            string path = request.RequestUri!.AbsolutePath;
            string json = path.EndsWith("/account/tenants", StringComparison.Ordinal) ? tenants : AccountTestContext.Ann;
            return Task.FromResult(AccountTestContext.Reply(HttpStatusCode.OK, json));
        }
    }
}
