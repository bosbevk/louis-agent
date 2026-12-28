using System.Net;
using LouisAgent.Web.Accounts.Components.Operators;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components.Web;

namespace LouisAgent.Web.Accounts.Tests.Components.Operators;

/// <summary>
/// Setting a new second step up where something went wrong: the button leads on again, and only a refusal of the
/// sign-in itself says the time is over.
/// </summary>
public class OperatorSetUpTryAgainTests
{
    private const string Gone =
        "This key can't be used any more, and nothing has changed. Press Set up an authenticator app again for a new one.";

    private const string FirstKey = "ABCDEFGHIJKLMNOP", SecondKey = "QRSTUVWXYZ234567";

    private static readonly AccountText Text = new();

    [Test]
    public async Task ANewKeyThatDidNotArrive_IsAskedForAgainByTheButton()
    {
        int asked = 0;
        var (host, cut) = await OpenAsync(request => PathOf(request) != "/account/authenticator" ? null
            : ++asked == 1 ? AccountTestContext.Reply(HttpStatusCode.InternalServerError)
            : Proposal(SecondKey, "second"));
        using var _ = host;

        await PressAsync(cut, Text.SetUpAnApp);
        string said = Notices(cut);
        await PressAsync(cut, Text.SetUpAnApp);

        Assert.Multiple(() =>
        {
            Assert.That(said, Is.EqualTo(Text.SomethingWentWrong));
            Assert.That(KeysShown(cut), Is.EqualTo(new[] { "qrst uvwx yz23 4567" }));
            Assert.That(Notices(cut), Is.Empty);
        });
    }

    [Test]
    public async Task AProposalThatIsGone_SaysSo_AndTheButtonGetsANewOne()
    {
        int asked = 0;
        var confirmed = new List<string>();
        var (host, cut) = await OpenAsync(request =>
        {
            if (PathOf(request) == "/account/authenticator")
                return ++asked == 1 ? Proposal(FirstKey, "first") : Proposal(SecondKey, "second");
            if (PathOf(request) != "/account/authenticator/confirm") return null;

            confirmed.Add(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            return AccountTestContext.Reply(HttpStatusCode.BadRequest,
                $$$"""{"errors":{"AuthenticatorProposalGone":["{{{Gone}}}"]}}""");
        });
        using var _ = host;

        await PressAsync(cut, Text.SetUpAnApp);
        await TurnOnAsync(cut);
        string said = Notices(cut);
        await PressAsync(cut, Text.SetUpAnApp);
        string[] shown = KeysShown(cut);
        await TurnOnAsync(cut);

        Assert.Multiple(() =>
        {
            Assert.That(said, Is.EqualTo(Gone));
            Assert.That(shown, Is.EqualTo(new[] { "qrst uvwx yz23 4567" }));
            Assert.That(confirmed, Has.Count.EqualTo(2));
            Assert.That(confirmed[^1], Does.Contain("\"proposal\":\"second\""));
        });
    }

    /// <summary>
    /// The host's own failure says nothing of the sign-in, so neither way of setting up takes it for the time being
    /// over.
    /// </summary>
    [Test]
    public async Task AFailureOfTheHostsOwn_SaysSomethingWentWrong_NotThatTheTimeIsOver([Values] bool isApp)
    {
        bool isBroken = false;
        var (host, cut) = await OpenAsync(request => PathOf(request) switch
        {
            "/account/manage/2fa" or "/account/authenticator/confirm" or "/account/passkeys/options" when isBroken =>
                AccountTestContext.Reply(HttpStatusCode.InternalServerError),
            "/account/authenticator" => Proposal(FirstKey, "first"),
            _ => null
        });
        using var _ = host;
        await PressAsync(cut, isApp ? Text.SetUpAnApp : Text.UseAPasskey);

        isBroken = true;
        if (isApp) await TurnOnAsync(cut);
        else await cut.Find("form").SubmitAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Notices(cut), Is.EqualTo(Text.SomethingWentWrong));
            Assert.That(cut.FindAll("button").Select(button => button.TextContent.Trim()),
                Does.Contain(Text.SetUpAnApp).And.Contain(Text.UseAPasskey));
        });
    }

    /// <summary>The operator who signed in with a recovery code, at what asks them for a second step.</summary>
    private static async Task<(TenantsHost, IRenderedComponent<OperatorSignIn>)> OpenAsync(
        Func<HttpRequestMessage, HttpResponseMessage?> answer)
    {
        var host = new TenantsHost(new TabStorage { HasPasskeys = true })
        {
            Me = TenantsHost.Person("ann", "own", "second-step-needed"),
            Instead = answer
        };
        await host.State.LoadAsync();
        return (host, host.Draw<OperatorSignIn>());
    }

    private static string PathOf(HttpRequestMessage request) => request.RequestUri!.AbsolutePath;

    private static HttpResponseMessage Proposal(string key, string proposal) => AccountTestContext.Reply(
        HttpStatusCode.OK, $$"""{"sharedKey":"{{key}}","proposal":"{{proposal}}"}""");

    private static Task PressAsync(IRenderedComponent<OperatorSignIn> cut, string words) =>
        cut.FindAll("button").Single(button => button.TextContent.Trim() == words)
            .ClickAsync(new MouseEventArgs());

    /// <summary>Types the app's first code and sends it.</summary>
    private static async Task TurnOnAsync(IRenderedComponent<OperatorSignIn> cut)
    {
        cut.Find("input[autocomplete=one-time-code]").Change("123456");
        await cut.Find("form").SubmitAsync();
    }

    private static string[] KeysShown(IRenderedComponent<OperatorSignIn> cut) =>
        [.. cut.FindAll(".code-lines li").Select(key => key.TextContent)];

    private static string Notices(IRenderedComponent<OperatorSignIn> cut) =>
        string.Join(' ', cut.FindAll(".form-notice").Select(notice => notice.TextContent.Trim()));
}
