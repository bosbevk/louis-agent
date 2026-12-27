using System.Net;
using LouisAgent.Web.Accounts.Components;

namespace LouisAgent.Web.Accounts.Tests.Components;

/// <summary>
/// The code box after a provider's sign-in sends whichever code was typed, and says why when it's refused.
/// </summary>
public class ExternalCodeFormTests
{
    /// <summary>The form over an API that refuses every code with this word, with this typed and sent.</summary>
    private static async Task<(BunitContext Context, StubHandler Handler, IRenderedComponent<ExternalCodeForm> Form)>
        RefusedAsync(string detail, string typed)
    {
        var (ctx, handler) = AccountTestContext.New(HttpStatusCode.Unauthorized,
            $$"""{"status":401,"detail":"{{detail}}"}""");
        var cut = ctx.Render<ExternalCodeForm>();
        cut.Find("input").Change(typed);
        await cut.Find("form").SubmitAsync();
        return (ctx, handler, cut);
    }

    /// <summary>Each refusal is said in the site's words.</summary>
    [TestCase("Failed", "That didn't work. Check the code and try again, or go back to sign in and start over.")]
    [TestCase("LockedOut", "Too many tries: this account is locked for a while.")]
    [TestCase("NotAllowed", "Confirm your email first: open the link we mailed you.")]
    public async Task ARefusedCode_SaysWhy(string detail, string words)
    {
        var (ctx, _, cut) = await RefusedAsync(detail, "000000");
        using var __ = ctx;

        Assert.That(cut.FindAll(".form-notice.is-error").Select(n => n.TextContent.Trim()),
            Is.EqualTo(new[] { words }));
    }

    /// <summary>Sending nothing only asks again, and the button can be pressed once more.</summary>
    [Test]
    public async Task AnEmptyBox_IsAskedForTheCodeAgain_NotToldItFailed()
    {
        var (ctx, handler, cut) = await RefusedAsync("RequiresTwoFactor", "");
        using var __ = ctx;

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests, Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".form-notice:not(.is-error)").Select(n => n.TextContent.Trim()),
                Is.EqualTo(new[] { "Now the code from your authenticator app, or one of your recovery codes." }));
            Assert.That(cut.Find("button[type=submit]").HasAttribute("disabled"), Is.False);
        });
    }

    /// <summary>A dashed code goes in the recovery field of the body.</summary>
    [Test]
    public async Task ARecoveryCode_GoesAsOne()
    {
        var (ctx, handler, _) = await RefusedAsync("Failed", "QW3RT-7YUIO");
        using var __ = ctx;

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Select(r => r.Url),
                Is.EqualTo(new[] { "http://localhost/account/external/code" }));
            Assert.That(handler.Requests.Select(r => r.Body), Has.One
                .Contains("\"twoFactorRecoveryCode\":\"QW3RT-7YUIO\"").And.Contains("\"twoFactorCode\":null"));
        });
    }
}
