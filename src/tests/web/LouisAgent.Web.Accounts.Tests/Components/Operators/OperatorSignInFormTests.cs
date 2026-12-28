using System.Net;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Components.Operators;

namespace LouisAgent.Web.Accounts.Tests.Components.Operators;

/// <summary>
/// The operator's sign-in itself: the password again with a code, what a refusal says, and the way in for an account
/// that has no password.
/// </summary>
public class OperatorSignInFormTests
{
    private const string GuideLink =
        "https://github.com/bosbevk/louis-agent/blob/main/src/docs/guides/spawn-a-site.md#become-the-operator";

    private static async Task<IRenderedComponent<OperatorSignIn>> Open(OperatorHost host)
    {
        await host.State.LoadAsync();
        return host.Context.Render<OperatorSignIn>();
    }

    private static async Task SignInAsync(IRenderedComponent<OperatorSignIn> cut, string code)
    {
        cut.Find("input[type=password]").Input("Pass!1word");
        cut.Find("input[autocomplete=one-time-code]").Change(code);
        await cut.Find("form").SubmitAsync();
    }

    [Test]
    public async Task ByCode_ThePasswordGoesAgain_WithTheCode_AndTheAdminOpens()
    {
        using var host = new OperatorHost { After = OperatorHost.Ready };
        var cut = host.OpenAdmin();

        cut.Find("input[type=password]").Input("Pass!1word");
        cut.Find("input[autocomplete=one-time-code]").Change("123456");
        await cut.Find("form").SubmitAsync();

        cut.WaitForState(() => cut.FindAll(".admin-page").Count == 1);
        Assert.That(JsonSerializer.Deserialize<LoginBody>(host.Sent("/account/login"), AccountJson.Web),
            Is.EqualTo(new LoginBody("ann@x.test", "Pass!1word", TwoFactorCode: "123456")));
    }

    [TestCase("RequiresTwoFactor",
        "Now the code from your authenticator app, or one of your recovery codes.")]
    [TestCase("Failed", "Wrong password or code.")]
    [TestCase("LockedOut", "Five wrong tries. Wait five minutes, then try again.")]
    [TestCase("NotAllowed", "This account may not sign in yet.")]
    public async Task ARefusal_IsSaidInPlainWords(string detail, string words)
    {
        using var host = new OperatorHost
        {
            Login = (HttpStatusCode.Unauthorized, $$"""{"detail":"{{detail}}"}""")
        };
        var cut = await Open(host);

        await SignInAsync(cut, "");

        Assert.That(cut.Find(".form-notice").TextContent.Trim(), Is.EqualTo(words));
    }

    [Test]
    public async Task APasswordAlone_ThatOpensNothing_SaysHowASecondStepIsSetUp()
    {
        using var host = new OperatorHost();
        var cut = await Open(host);

        await SignInAsync(cut, "");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("This account has no second step."));
            Assert.That(cut.FindAll($"a[href='{GuideLink}']"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task WithoutAPassword_TheWayIsTheProvider_AndBackToThisPage()
    {
        using var host = new OperatorHost
        {
            Me = (HttpStatusCode.OK,
                """{"userId":"ann","tenantId":"own","email":"ann@x.test","emailConfirmed":true,"logins":["google"],"hasPassword":false,"operator":"second-step-needed"}"""),
            Providers = (HttpStatusCode.OK,
                """{"providers":[{"name":"google","label":"Google","enabled":true}]}""")
        };
        host.Navigation.NavigateTo("admin/budgets");

        var cut = await Open(host);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("input[type=password]"), Is.Empty);
            Assert.That(cut.FindAll(".sign-in-buttons a").Select(link => link.GetAttribute("href")),
                Is.EqualTo(new[] { "account/external/google?returnUrl=admin%2Fbudgets" }));
        });
    }
}
