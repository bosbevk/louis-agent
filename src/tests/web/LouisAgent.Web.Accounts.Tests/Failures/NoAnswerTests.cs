using System.Net;
using LouisAgent.Web.Accounts.Pages;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Accounts.Tests.Components;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Components.Chat.Header;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace LouisAgent.Web.Accounts.Tests.Failures;

/// <summary>
/// No call that gets no answer takes a page with it: every page as it opens and every button, with each way a call
/// fails, stays drawn, lets its busy state go, says something went wrong and can be pressed again.
/// </summary>
public class NoAnswerTests
{
    private const string OwnWords = "The API's own words.";

    private static readonly AccountText Text = new();

    /// <summary>Every page this library routes to, found by its route, so a new one can't be left out.</summary>
    private static Type[] Pages =>
    [
        .. typeof(LoginPage).Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(RouteAttribute), inherit: false))
            .OrderBy(type => type.Name)
    ];

    /// <summary>The pages that, once who is signed in is known, ask the API nothing as they open.</summary>
    private static readonly Type[] AskNothingMore =
        [typeof(ConfirmEmailPage), typeof(ForgotPasswordPage), typeof(ResetPasswordPage)];

    /// <summary>Each page, from its first look and once who is there is known, with each failure.</summary>
    private static IEnumerable<TestCaseData> Openings =>
        from page in Pages
        from isWhoKnown in new[] { false, true }
        where !isWhoKnown || !AskNothingMore.Contains(page)
        from failure in Enum.GetValues<Failure>()
        select new TestCaseData(page, failure, isWhoKnown);

    private static IEnumerable<TestCaseData> PressesThatFail =>
        from press in Presses.All
        from failure in press.ReadsBack
            ? [.. FailureReplies.OfAnyCall, .. FailureReplies.OfWhatIsReadBack]
            : FailureReplies.OfAnyCall
        select new TestCaseData(press, failure);

    private static IEnumerable<Press> PressesThatSayARefusal => Presses.All.Where(press => press.SaysRefusal);

    /// <summary>A page new to the library fails here until its buttons are among the presses.</summary>
    [Test]
    public void EveryPage_HasItsButtonsAmongThePresses()
    {
        var pressed = Presses.All.Select(press => press.Part).ToHashSet();

        Assert.That(Pages.Where(page => !pressed.Contains(page)), Is.EqualTo(new[] { typeof(ConfirmEmailPage) }),
            "the one page that calls nothing");
    }

    /// <summary>
    /// A page opens with nothing answering, either from its first look or once who is signed in is known. A kept admin
    /// key has every page's frame ask about the accounts, so no page opens without a call.
    /// </summary>
    [TestCaseSource(nameof(Openings))]
    public async Task APage_IsStillDrawn_WhateverItsCallsMeetAsItOpens(Type page, object met, bool isWhoKnown)
    {
        var failure = (Failure)met;
        bool saysSo = isWhoKnown && (page == typeof(ProfilePage) || page == typeof(WhichOnePage));
        var browser = new TabStorage { HasPasskeys = true, Kept = { [ChatStore.AdminKeyKey] = "kept-key" } };
        using var host = new TenantsHost(browser);
        if (page.IsDefined(typeof(AuthorizeAttribute), inherit: true))
            host.Me = TenantsHost.Person("ann", page == typeof(NoAccessPage) ? null : "home");
        if (isWhoKnown) await host.State.LoadAsync();
        // Either in place of who is there reads as nobody signed in, which the words here aren't about.
        host.Instead = request =>
            FailureReplies.OfWhatIsReadBack.Contains(failure) && saysSo && IsAboutWho(request) ? null : failure.Meet();
        int asked = host.Asked.Count;

        var cut = host.Open(page);

        Assert.That(host.Asked.Count, Is.GreaterThan(asked), "it asked, so there was something to fail");
        Assert.That(host.Broke.IsCompleted, Is.False);
        Assert.That(cut.Markup.Trim().Length > 0 || host.Went.Count > 0, "drawn, or gone to sign in");
        if (saysSo) Assert.That(Notices(cut), Does.Contain(Text.SomethingWentWrong));
    }

    /// <summary>Somebody with one tenant has it chosen as the page opens; where that fails they get its row.</summary>
    [Test]
    public void TheOnlyTenant_ThatCannotBeChosen_CanBePressed(
        [ValueSource(typeof(FailureReplies), nameof(FailureReplies.OfAnyCall))] Failure failure)
    {
        var press = Presses.All.Single(one => one.Name == "choose a tenant") with { Tenants = ["Farm"] };
        using var host = press.Load(() => failure.Meet());

        var cut = host.Open(press.Part);

        Assert.That(Notices(cut), Does.Contain(Text.SomethingWentWrong));
        Assert.That(Press.ButtonOf(cut, new Step("Farm")).HasAttribute("disabled"), Is.False);
    }

    /// <summary>
    /// The page says so, stays where it is with the same person signed in, and the button works again.
    /// </summary>
    [TestCaseSource(nameof(PressesThatFail))]
    public async Task APress_WithoutAnAnswer_SaysSo_AndCanBePressedAgain(object pressed, Failure failure)
    {
        var (cut, host, step, before) = await PressAsync((Press)pressed, () => failure.Meet());
        using var _ = host;

        Assert.Multiple(() =>
        {
            Assert.That(host.Broke.IsCompleted, Is.False);
            Assert.That(Notices(cut), Does.Contain(((Press)pressed).Says));
            Assert.That(Press.ButtonOf(cut, step).HasAttribute("disabled"), Is.False);
            Assert.That((host.State.SignedIn, host.Went.Count), Is.EqualTo(before), "nobody signed out or sent on");
        });
    }

    /// <summary>A refusal with words of its own is read as it is, not as no answer.</summary>
    [TestCaseSource(nameof(PressesThatSayARefusal))]
    public async Task ARefusal_WithItsOwnWords_KeepsThem(object pressed)
    {
        var (cut, host, _, _) = await PressAsync((Press)pressed, () => AccountTestContext.Reply(
            HttpStatusCode.BadRequest, $$$"""{"errors":{"Rule":["{{{OwnWords}}}"]}}"""));
        using var __ = host;

        Assert.That(Notices(cut), Does.Contain(OwnWords));
    }

    /// <summary>
    /// The menu has no place to say a thing, so the profile says it, and they are still signed in.
    /// </summary>
    [Test]
    public async Task TheMenusSignOut_WithoutAnAnswer_StaysSignedIn_AndGoesToSayIt(
        [ValueSource(typeof(FailureReplies), nameof(FailureReplies.OfAnyCall))] Failure failure)
    {
        using var host = new TenantsHost { Me = TenantsHost.Person("ann", "home") };
        host.Use(new ChatText());
        host.Instead = request => request.RequestUri!.AbsolutePath == "/account/logout" ? failure.Meet() : null;
        await host.State.LoadAsync();
        var cut = host.Draw<ProfileMenu>();

        await cut.FindAll("button").Single(button => button.TextContent.Trim() == new ChatText().SignOut)
            .ClickAsync(new MouseEventArgs());

        Assert.Multiple(() =>
        {
            Assert.That(host.Broke.IsCompleted, Is.False);
            Assert.That(host.State.SignedIn, Is.True);
            Assert.That(host.Went.Select(went => went.Uri), Is.EqualTo(new[] { "profile?failed=signout" }));
        });
    }

    /// <summary>Said at the top, where whoever was sent there looks first, with the button still below.</summary>
    [Test]
    public void TheProfile_SaysTheMenusSignOutDidNotWork()
    {
        using var host = new TenantsHost { Me = TenantsHost.Person("ann", "home") };
        host.GoTo("profile?failed=signout");

        var cut = host.Open(typeof(ProfilePage));

        Assert.That(cut.Find(".form-notice").TextContent.Trim(), Is.EqualTo(Text.SignOutFailed));
        Assert.That(Press.ButtonOf(cut, new Step(Text.SignOut)).HasAttribute("disabled"), Is.False);
    }

    /// <summary>Opens the page, takes the steps to its button, and presses it with the call failing.</summary>
    private static async Task<(IRenderedComponent<IComponent> Cut, TenantsHost Host, Step Step, (bool, int) Before)>
        PressAsync(Press press, Func<HttpResponseMessage> met)
    {
        bool isFailing = false;
        var host = press.Load(() => isFailing ? met() : null);
        var cut = await press.OpenAsync(host);
        foreach (var step in press.Steps[..^1]) await Press.TakeAsync(cut, step);
        var before = (host.State.SignedIn, host.Went.Count);

        isFailing = true;
        await Press.TakeAsync(cut, press.Steps[^1]);
        return (cut, host, press.Steps[^1], before);
    }

    /// <summary>The two calls that say whether there are accounts and who is there.</summary>
    private static bool IsAboutWho(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath is "/account/me" or "/account/providers";

    /// <summary>What the page says, every notice of it.</summary>
    private static string Notices(IRenderedComponent<IComponent> cut) =>
        string.Join(' ', cut.FindAll(".form-notice").Select(notice => notice.TextContent.Trim()));
}
