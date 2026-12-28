using System.Net;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Components.TwoFactor;

namespace LouisAgent.Web.Accounts.Tests.Components.TwoFactor;

/// <summary>
/// The two-factor section over a scripted API: off, it shows the key and the app's link; the first code turns it
/// on and the recovery codes show once; on, it turns off again.
/// </summary>
public class TwoFactorSectionTests
{
    private const string Off =
        """{"sharedKey":"ABCDEFGHIJKLMNOP","recoveryCodesLeft":0,"recoveryCodes":null,"isTwoFactorEnabled":false,"isMachineRemembered":false}""";

    private const string On =
        """{"sharedKey":"ABCDEFGHIJKLMNOP","recoveryCodesLeft":10,"recoveryCodes":["aaaaa-bbbbb","ccccc-ddddd"],"isTwoFactorEnabled":true,"isMachineRemembered":false}""";

    private const string OnQuiet =
        """{"sharedKey":"ABCDEFGHIJKLMNOP","recoveryCodesLeft":7,"recoveryCodes":null,"isTwoFactorEnabled":true,"isMachineRemembered":false}""";

    private const string OffWithANewKey =
        """{"sharedKey":"QRSTUVWXYZ234567","recoveryCodesLeft":7,"recoveryCodes":null,"isTwoFactorEnabled":false,"isMachineRemembered":false}""";

    /// <summary>
    /// The API as scripted: a body that enables answers on with the codes, one that asks for a new key answers off
    /// with it; otherwise the state given.
    /// </summary>
    private static HttpResponseMessage Answer(HttpRequestMessage request, string state)
    {
        string body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
        if (body.Contains("\"enable\":true", StringComparison.Ordinal))
            return AccountTestContext.Reply(HttpStatusCode.OK, On);

        return body.Contains("\"resetSharedKey\":true", StringComparison.Ordinal)
            ? AccountTestContext.Reply(HttpStatusCode.OK, OffWithANewKey)
            : AccountTestContext.Reply(HttpStatusCode.OK, state);
    }

    private static readonly AccountInfo Ann = new("1", "home", "ann@x.test", "Ann", true, [], true);

    private static IRenderedComponent<TwoFactorSection> Render(BunitContext ctx) =>
        ctx.Render<TwoFactorSection>(p => p.Add(s => s.Me, Ann));

    [Test]
    public void Off_ShowsTheKey_AndTheLinkForTheApp()
    {
        var (ctx, _) = AccountTestContext.New(request => Answer(request, Off));
        using var __ = ctx;

        var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".code-lines li").TextContent, Is.EqualTo("abcd efgh ijkl mnop"));
            Assert.That(cut.Find("a").GetAttribute("href"),
                Is.EqualTo("otpauth://totp/localhost:ann%40x.test?secret=ABCDEFGHIJKLMNOP&issuer=localhost&digits=6"));
            Assert.That(cut.Find("button").TextContent, Is.EqualTo("Turn on"));
        }));
    }

    [Test]
    public void TheFirstCode_TurnsItOn_AndShowsTheRecoveryCodesOnce()
    {
        var (ctx, handler) = AccountTestContext.New(request => Answer(request, Off));
        using var _ = ctx;
        var cut = Render(ctx);
        cut.WaitForElement("form");

        cut.Find("input[type=text]").Change("123456");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".form-notice").TextContent, Does.Contain("is on"));
            Assert.That(cut.FindAll(".form-section .form-section .code-lines li").Select(li => li.TextContent),
                Is.EqualTo(new[] { "aaaaa-bbbbb", "ccccc-ddddd" }));
            Assert.That(cut.Find("p").TextContent, Is.Not.Empty);
        }));
        Assert.That(handler.Requests.Last().Body,
            Does.Contain("\"enable\":true").And.Contain("\"twoFactorCode\":\"123456\""));
    }

    /// <summary>A code box that was emptied sends an empty code.</summary>
    [Test]
    public async Task AnEmptiedCodeBox_IsSentAsEmpty()
    {
        var (ctx, handler) = AccountTestContext.New(request => Answer(request, Off));
        using var _ = ctx;
        var cut = Render(ctx);
        cut.WaitForElement("form");
        cut.Find("input[type=text]").Change("12");
        cut.Find("input[type=text]").Change("");

        await cut.Find("form").SubmitAsync();

        Assert.That(handler.Requests.Select(r => r.Body), Has.One.Contains("\"twoFactorCode\":\"\""));
    }

    [Test]
    public void On_SaysHowManyCodesAreLeft_AndTurnsOff()
    {
        var (ctx, handler) = AccountTestContext.New(request => Answer(request, OnQuiet));
        using var _ = ctx;
        var cut = Render(ctx);
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("7 recovery codes left.")));
        Assert.That(cut.FindAll(".code-lines"), Is.Empty, "no codes without a call that made them");

        cut.FindAll("button").Single(b => b.TextContent == "Turn off").Click();

        cut.WaitForAssertion(() => Assert.That(handler.Requests.Last().Body, Does.Contain("\"enable\":false")));
    }

    /// <summary>Turning it off asks for a new key in the same call, and the page shows the one in the reply.</summary>
    [Test]
    public async Task TurningItOff_AsksForANewKey_AndShowsIt()
    {
        var (ctx, handler) = AccountTestContext.New(request => Answer(request, OnQuiet));
        using var _ = ctx;
        var cut = Render(ctx);
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("7 recovery codes left.")));

        await cut.FindAll("button").Single(b => b.TextContent == "Turn off").ClickAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Last().Body,
                Does.Contain("\"enable\":false").And.Contain("\"resetSharedKey\":true"));
            Assert.That(cut.FindAll(".code-lines li").Select(li => li.TextContent),
                Is.EqualTo(new[] { "qrst uvwx yz23 4567" }));
        });
    }
}
