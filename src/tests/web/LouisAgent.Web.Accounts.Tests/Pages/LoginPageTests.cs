using System.Net;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Pages;
using LouisAgent.Web.Accounts.Tests.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Pages;

/// <summary>
/// The sign-in page draws the form for a guest, and sends a signed-in person on, only ever to one of our pages. After
/// a provider it asks for the code that is left, or says why it stopped.
/// </summary>
public class LoginPageTests
{
    private const string Providers =
        """{"providers":[{"name":"google","label":"Google","enabled":true},{"name":"microsoft","label":"Microsoft","enabled":true}]}""";

    /// <summary>
    /// The page's context at this address, for someone signed in or for a guest who is signed in once a code passes.
    /// </summary>
    private static (BunitContext Context, StubHandler Handler, NavigationManager Navigation) At(string address,
        bool signedIn = false)
    {
        bool isIn = signedIn;
        var (ctx, handler) = AccountTestContext.New(request =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/external/code", StringComparison.Ordinal)) isIn = true;
            if (!path.EndsWith("/me", StringComparison.Ordinal))
                return AccountTestContext.Reply(HttpStatusCode.OK, Providers);
            return isIn
                ? AccountTestContext.Reply(HttpStatusCode.OK, AccountTestContext.Ann)
                : AccountTestContext.Reply(HttpStatusCode.Unauthorized);
        });
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(address);
        return (ctx, handler, navigation);
    }

    /// <summary>The code step is one box, its words and the way back, with no other way in.</summary>
    [Test]
    public void AfterAProvider_AsksForTheCode()
    {
        var (ctx, _, _) = At("login?step=code&returnUrl=%2Fgesels");
        using var __ = ctx;

        var cut = ctx.Render<LoginPage>();
        cut.WaitForState(() => cut.FindAll("form.form-box").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".form-notice:not(.is-error)").Select(n => n.TextContent.Trim()),
                Is.EqualTo(new[] { "Now the code from your authenticator app, or one of your recovery codes." }));
            Assert.That(cut.FindAll("label .field-label").Select(l => l.TextContent),
                Is.EqualTo(new[] { "The code from the app" }));
            Assert.That(cut.FindAll("input"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".sign-in-buttons"), Is.Empty);
            Assert.That(cut.Find(".form-links a").GetAttribute("href"), Is.EqualTo("login"));
        });
    }

    /// <summary>The step opens ready to be typed into.</summary>
    [Test]
    public void TheCodeStep_PutsTheCursorInTheBox()
    {
        var (ctx, _, _) = At("login?step=code");
        using var __ = ctx;

        var cut = ctx.Render<LoginPage>();
        cut.WaitForState(() => cut.FindAll("form.form-box").Count == 1);

        ctx.JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(cut.Find("input"));
    }

    /// <summary>Someone signed in isn't sent away while a code is still asked for.</summary>
    [Test]
    public void TheCodeStep_StaysOpen_ForSomeoneSignedIn()
    {
        var (ctx, _, navigation) = At("login?step=code&returnUrl=%2Fgesels", signedIn: true);
        using var __ = ctx;

        var cut = ctx.Render<LoginPage>();
        cut.WaitForState(() => ctx.Services.GetRequiredService<AccountState>().Loaded);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("input[autocomplete=one-time-code]"), Has.Count.EqualTo(1));
            Assert.That(navigation.Uri, Is.EqualTo("http://localhost/login?step=code&returnUrl=%2Fgesels"));
        });
    }

    /// <summary>The code is posted, and the person goes on, through the same check as any sign-in.</summary>
    [TestCase("%2Fgesels", "http://localhost/gesels")]
    [TestCase("%2F%2Fevil.test", "http://localhost/")]
    public async Task TheCode_SignsIn_AndGoesOnToOneOfOurPages(string returnUrl, string goesTo)
    {
        var (ctx, handler, navigation) = At($"login?step=code&returnUrl={returnUrl}");
        using var __ = ctx;
        var cut = ctx.Render<LoginPage>();
        cut.WaitForState(() => cut.FindAll("form.form-box").Count == 1);

        cut.FindAll("input").First().Change("123456");
        await cut.Find("form").SubmitAsync();

        Assert.Multiple(() =>
        {
            Assert.That(navigation.Uri, Is.EqualTo(goesTo));
            Assert.That(handler.Requests.Where(r => r.Url.EndsWith("account/external/code", StringComparison.Ordinal))
                .Select(r => r.Body), Has.One.Contains("\"twoFactorCode\":\"123456\""));
        });
    }

    /// <summary>Why it stopped is said over the usual form, naming only a provider the API lists.</summary>
    [TestCase("sign-in-first", "google",
        "You already have an account with this email. Sign in the way you did before, then add Google on your profile.")]
    [TestCase("unproved", "microsoft",
        "Microsoft can't confirm that this email is yours. Sign in with your email, or create an account, then add Microsoft on your profile.")]
    [TestCase("sign-in-first", "zzz-nobody",
        "You already have an account with this email. Sign in the way you did before, then add the provider on your profile.")]
    [TestCase("unproved", "zzz-nobody",
        "The provider can't confirm that this email is yours. Sign in with your email, or create an account, then add the provider on your profile.")]
    [TestCase("external", null, "Signing in through the provider didn't work. Try again, or use your password.")]
    public void AProvidersStop_IsSaidOverTheForm(string failed, string? provider, string words)
    {
        var (ctx, _, _) = At(provider is null
            ? $"login?failed={failed}"
            : $"login?failed={failed}&provider={provider}");
        using var __ = ctx;

        var cut = ctx.Render<LoginPage>();
        cut.WaitForState(() => cut.FindAll(".sign-in-buttons").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".form-notice.is-error").Select(n => n.TextContent.Trim()),
                Is.EqualTo(new[] { words }));
            Assert.That(cut.Markup, Does.Not.Contain("zzz-nobody"));
            Assert.That(cut.FindAll("input[type=email]"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void AGuest_SeesTheForm_InEnglish()
    {
        var (ctx, _) = AccountTestContext.New(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal)
                ? AccountTestContext.Reply(HttpStatusCode.Unauthorized)
                : AccountTestContext.Reply(HttpStatusCode.OK, """{"providers":[]}"""));
        using var __ = ctx;

        var cut = ctx.Render<LoginPage>();

        cut.WaitForState(() => cut.FindAll("form.form-box").Count > 0);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Sign in"));
            Assert.That(cut.FindAll("form.form-box"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// Somebody signed in who is in no tenant yet is asked which one, and keeps where they were going.
    /// </summary>
    [TestCase("login?returnUrl=%2Fgesels", "http://localhost/choose?returnUrl=%2Fgesels")]
    [TestCase("login", "http://localhost/choose")]
    public void SomeoneInNoTenantYet_IsAskedWhichOne(string address, string goesTo)
    {
        var (ctx, _) = AccountTestContext.New(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal)
                ? AccountTestContext.Reply(HttpStatusCode.OK,
                    AccountTestContext.Ann.Replace("\"tenantId\":\"home\",", "", StringComparison.Ordinal))
                : AccountTestContext.Reply(HttpStatusCode.OK, """{"providers":[]}"""));
        using var __ = ctx;
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(address);
        string asked = navigation.Uri;

        var cut = ctx.Render<LoginPage>();
        cut.WaitForState(() => navigation.Uri != asked);

        Assert.That(navigation.Uri, Is.EqualTo(goesTo));
    }

    [Test]
    public void SomeoneSignedIn_IsSentOn_ToOneOfOurPages()
    {
        var (ctx, _) = AccountTestContext.New(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal)
                ? AccountTestContext.Reply(HttpStatusCode.OK, AccountTestContext.Ann)
                : AccountTestContext.Reply(HttpStatusCode.OK, """{"providers":[]}"""));
        using var __ = ctx;
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(navigation.GetUriWithQueryParameter("returnUrl", "//evil.test"));

        string asked = navigation.Uri;

        var cut = ctx.Render<LoginPage>();
        cut.WaitForState(() => navigation.Uri != asked);

        // Home, not evil.test: the query's address is checked before it's followed.
        Assert.That(navigation.Uri, Is.EqualTo("http://localhost/"));
    }
}
