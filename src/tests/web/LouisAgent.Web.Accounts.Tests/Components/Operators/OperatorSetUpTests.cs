using System.Text.Json;
using AngleSharp.Dom;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Web.Accounts.Components.Operators;
using LouisAgent.Web.Accounts.Scripts;

namespace LouisAgent.Web.Accounts.Tests.Components.Operators;

/// <summary>
/// After a recovery code the operator sets a new second step up, in the profile's own parts, and then signs in with
/// it. The API says whether this sign-in may still do that.
/// </summary>
public class OperatorSetUpTests
{
    private const string UseApp = "Set up an authenticator app";

    private static async Task<IRenderedComponent<OperatorSignIn>> Open(OperatorHost host)
    {
        await host.State.LoadAsync();
        return host.Context.Render<OperatorSignIn>();
    }

    private static IElement Button(IRenderedComponent<OperatorSignIn> cut, string words) =>
        cut.FindAll("button").Single(button => button.TextContent.Trim() == words);

    private static IEnumerable<string> Buttons(IRenderedComponent<OperatorSignIn> cut) =>
        cut.FindAll("button").Select(button => button.TextContent.Trim());

    [Test]
    public async Task ARecoveryCode_LeadsToSettingANewSecondStepUp()
    {
        using var host = new OperatorHost();
        var cut = await Open(host);

        cut.Find("input[type=password]").Input("Pass!1word");
        cut.Find("input[autocomplete=one-time-code]").Change("aaaaa-bbbbb");
        host.MayChange = true;
        await cut.Find("form").SubmitAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Buttons(cut), Is.EqualTo(new[] { UseApp, "Use a passkey" }));
            Assert.That(cut.FindAll("input"), Is.Empty);
            Assert.That(JsonSerializer.Deserialize<LoginBody>(host.Sent("/account/login"), AccountJson.Web),
                Is.EqualTo(new LoginBody("ann@x.test", "Pass!1word", TwoFactorRecoveryCode: "aaaaa-bbbbb")));
        });
    }

    /// <summary>A page loaded anew, and one a provider sent back, still offers it.</summary>
    [Test]
    public async Task ASignInThatMayChangeIt_IsOfferedThatAtOnce()
    {
        using var host = new OperatorHost { MayChange = true };

        var cut = await Open(host);

        Assert.That(Buttons(cut), Is.EqualTo(new[] { UseApp, "Use a passkey" }));
    }

    /// <summary>
    /// The new key is only a proposal: Identity's own route, which would end the old app at once, is only ever asked
    /// how things stand.
    /// </summary>
    [Test]
    public async Task TheApp_GetsANewKey_ShowsNewRecoveryCodesOnce_ThenAsksToSignInWithIt()
    {
        using var host = new OperatorHost { MayChange = true };
        var cut = await Open(host);

        await Button(cut, UseApp).ClickAsync();
        string shown = cut.Find(".code-lines li").TextContent;
        cut.Find("input[autocomplete=one-time-code]").Change("123456");
        await cut.Find("form").SubmitAsync();

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EqualTo("qrst uvwx yz23 4567"));
            Assert.That(host.Handler.Requests.Where(call => call.Url.EndsWith("/2fa", StringComparison.Ordinal))
                    .Select(call => JsonSerializer.Deserialize<TwoFactorBody>(call.Body!, AccountJson.Web)),
                Is.All.EqualTo(new TwoFactorBody()));
            Assert.That(JsonSerializer.Deserialize<ConfirmAuthenticatorBody>(
                    host.Sent("/account/authenticator/confirm"), AccountJson.Web),
                Is.EqualTo(new ConfirmAuthenticatorBody("sealed", "123456")));
            Assert.That(cut.FindAll(".code-lines li").Select(code => code.TextContent),
                Is.EqualTo(new[] { "aaaaa-bbbbb", "ccccc-ddddd" }));
            Assert.That(Buttons(cut), Is.EqualTo(new[] { "Sign in with it" }));
        });
        await Button(cut, "Sign in with it").ClickAsync();
        Assert.That(cut.FindAll("input[type=password]"), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task APasskey_IsAdded_ThenAsksToSignInWithIt()
    {
        using var host = new OperatorHost { MayChange = true };
        var passkeys = host.Context.JSInterop.SetupModule(AccountScripts.Passkeys);
        passkeys.Setup<bool>("supported").SetResult(true);
        passkeys.Setup<string>("create", _ => true).SetResult("""{"id":"cred-1"}""");
        var cut = await Open(host);

        await Button(cut, "Use a passkey").ClickAsync();
        await cut.Find("form").SubmitAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("The passkey is added."));
            Assert.That(Buttons(cut), Is.EqualTo(new[] { "Sign in with it" }));
        });
    }

    [Test]
    public async Task AWrongFirstCode_IsSaid_AndTheSettingUpGoesOn()
    {
        using var host = new OperatorHost { MayChange = true, IsCodeWrong = true };
        var cut = await Open(host);
        await Button(cut, UseApp).ClickAsync();

        cut.Find("input[autocomplete=one-time-code]").Change("000000");
        await cut.Find("form").SubmitAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".form-notice").TextContent, Does.Contain("Not the new app's code."));
            Assert.That(Buttons(cut), Does.Contain(UseApp).And.Contain("Turn on"));
        });
    }

    [TestCase(UseApp)]
    [TestCase("Use a passkey")]
    public async Task WhenTheHourIsOver_ItSaysToStartAgain(string way)
    {
        using var host = new OperatorHost { MayChange = true };
        var passkeys = host.Context.JSInterop.SetupModule(AccountScripts.Passkeys);
        passkeys.Setup<bool>("supported").SetResult(true);
        var cut = await Open(host);
        if (way != UseApp) await Button(cut, way).ClickAsync();
        host.MayChange = false;

        if (way == UseApp) await Button(cut, way).ClickAsync();
        else await cut.Find("form").SubmitAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".form-notice").TextContent.Trim(),
                Is.EqualTo("The time is over. Sign in with a recovery code to start again."));
            Assert.That(cut.FindAll("input[type=password]"), Has.Count.EqualTo(1));
        });
    }
}
