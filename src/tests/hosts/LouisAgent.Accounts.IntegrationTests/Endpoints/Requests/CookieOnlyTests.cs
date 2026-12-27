using System.Net;
using System.Net.Http.Json;
using System.Text;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;

/// <summary>
/// A sign-in is a cookie and nothing else: asking for anything else is refused the same way whoever asks, and the
/// route that renews a token is no address here. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class CookieOnlyTests
{
    private const string Database = "puls_accounts_test_cookie_only";
    private const string Password = "Long-enough-1";

    /// <summary>An account that signs in with its password alone, and one that has a second step.</summary>
    private const string Ann = "ann@example.com", Ben = "ben@example.com";

    /// <summary>The whole refusal of a sign-in that asks for no cookie.</summary>
    private const string Refusal =
        """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or """ +
        """more validation errors occurred.","status":400,"errors":{"useCookies":["Signing in gives a cookie: """ +
        """ask for one with useCookies=true, or useSessionCookies=true for one that ends with the browser."]}}""";

    private AccountsTestHost _host = null!;
    private TwoFactorReply _secondStep = null!;

    [OneTimeSetUp]
    public async Task StartWithBothKindsOfAccount()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: ServerAnswers.Map);
        using var anns = _host.NewBrowser();
        await _host.SignUpAsync(anns, Ann, Password);
        await _host.SignUpAsync(Ben, Password);
        var key = await SetSecondStepAsync(new TwoFactorBody());
        _secondStep = await SetSecondStepAsync(new TwoFactorBody(true, Totp.Now(key.SharedKey)));
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>
    /// Whatever the password, and with a second step or none, the answer is one and the same: no cookie comes with
    /// it, no failed try is counted and no recovery code is spent.
    /// </summary>
    [Test, Combinatorial]
    public async Task ASignInThatAsksForNoCookie_IsRefusedAlike_WhoeverItIs(
        [Values("", "?useCookies=false", "?useSessionCookies=false", "?useCookies=false&useSessionCookies=false")]
        string query, [Values("ann", "ann, wrong password", "ben", "ben, app's code", "ben, recovery code", "nobody")]
        string who)
    {
        using var stranger = _host.PlainClient();

        using var answer = await stranger.PostAsJsonAsync("/account/login" + query, BodyOf(who), AccountJson.Web);

        string said = await answer.Content.ReadAsStringAsync();
        await using var db = Open(Database);
        int tries = await db.Users.SumAsync(user => user.AccessFailedCount);
        var secondStep = await SetSecondStepAsync(new TwoFactorBody());
        Assert.Multiple(() =>
        {
            Assert.That((int)answer.StatusCode, Is.EqualTo(400), said);
            Assert.That(said, Is.EqualTo(Refusal));
            Assert.That(answer.Headers.Contains("Set-Cookie"), Is.False, "a cookie came with the refusal");
            Assert.That(tries, Is.Zero);
            Assert.That(secondStep.RecoveryCodesLeft, Is.EqualTo(10));
        });
    }

    /// <summary>Either kind of cookie signs a person in, with a second step or none.</summary>
    [Test, Combinatorial]
    public async Task ASignInThatAsksForACookie_GetsIt(
        [Values("?useCookies=true", "?useSessionCookies=true", "?useCookies=false&useSessionCookies=true")]
        string query, [Values("ann", "ben, app's code")] string who)
    {
        using var browser = _host.NewBrowser();

        using var answer = await browser.PostAsJsonAsync("/account/login" + query, BodyOf(who), AccountJson.Web);
        using var me = await browser.GetAsync("/account/me");

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await answer.Content.ReadAsStringAsync(), Is.Empty);
        Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>The route that renews a token answers as an address that isn't there, whatever it is sent.</summary>
    [TestCase("POST", """{"refreshToken":null}""")]
    [TestCase("POST", """{"refreshToken":""}""")]
    [TestCase("POST", """{"refreshToken":"abc"}""")]
    [TestCase("POST", "{}")]
    [TestCase("POST", "")]
    [TestCase("GET", null)]
    public async Task RenewingAToken_IsNoAddressHere(string method, string? body)
    {
        using var renewed = await SendAsync(method, "/account/refresh", body);
        using var nowhere = await SendAsync(method, "/account/not-there", body);

        Assert.That(renewed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(renewed.ToString(), Is.EqualTo(nowhere.ToString()), "the status and the headers");
        Assert.That(await renewed.Content.ReadAsStringAsync(), Is.EqualTo(await nowhere.Content.ReadAsStringAsync()));
    }

    /// <summary>The body this person signs in with.</summary>
    private LoginBody BodyOf(string who) => who switch
    {
        "ann" => new LoginBody(Ann, Password),
        "ann, wrong password" => new LoginBody(Ann, "Not-this-1"),
        "ben" => new LoginBody(Ben, Password),
        "ben, app's code" => new LoginBody(Ben, Password, Totp.Now(_secondStep.SharedKey)),
        "ben, recovery code" => new LoginBody(Ben, Password, TwoFactorRecoveryCode: _secondStep.RecoveryCodes![0]),
        _ => new LoginBody("nobody@example.com", Password)
    };

    /// <summary>Ben's second step, read or changed, in the browser he is signed in with.</summary>
    private async Task<TwoFactorReply> SetSecondStepAsync(TwoFactorBody body)
    {
        using var answer = await _host.Client.PostAsJsonAsync("/account/manage/2fa", body, AccountJson.Web);
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<TwoFactorReply>(AccountJson.Web))!;
    }

    /// <summary>One request from a browser with no cookie, its body sent as it stands.</summary>
    private async Task<HttpResponseMessage> SendAsync(string method, string address, string? body)
    {
        using var stranger = _host.PlainClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), address);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return await stranger.SendAsync(request);
    }
}
