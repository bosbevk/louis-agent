using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Accounts.IntegrationTests.ScriptedProvider;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;

/// <summary>
/// An account with a second step is asked for it through a linked provider too: the app's code or a recovery code
/// signs in, and a wrong one doesn't and counts towards the lockout, however many arrive together. Runs when
/// <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class ExternalCodeTests
{
    private const string Database = "puls_accounts_test_external_code";
    private const string CodeRoute = "/account/external/code";

    /// <summary>A code no app shows and no recovery code is.</summary>
    private const string Wrong = "not-a-code";

    /// <summary>What <see cref="AnswerAsync"/> says of a code that signed in.</summary>
    private const string SignedIn = "OK";

    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: Map);
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>A person with a linked Google login and the second step on, by their own name.</summary>
    private async Task<Person> SetUpAsync(string name)
    {
        string email = $"{name}@example.com";
        using var theirs = _host.NewBrowser();
        await _host.SignUpAsync(theirs, email, "Long-enough-1");
        var me = await theirs.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web);

        var google = new ScriptedAnswer("google", name, email, Xsrf: me!.UserId);
        using var linked = await ComeBackAsync(theirs, google, link: true);
        Assert.That(linked.Headers.Location?.ToString(), Is.EqualTo("/profile"));

        var off = await TwoFactorAsync(theirs, new TwoFactorBody());
        var on = await TwoFactorAsync(theirs, new TwoFactorBody(Enable: true, TwoFactorCode: Totp.Now(off.SharedKey)));
        return new Person(me.UserId, google with { Xsrf = null }, off.SharedKey, on.RecoveryCodes![0]);
    }

    /// <summary>A call to Identity's two-factor route, read as our reply record.</summary>
    private static async Task<TwoFactorReply> TwoFactorAsync(HttpClient browser, TwoFactorBody body)
    {
        using var response = await browser.PostAsJsonAsync("/account/manage/2fa", body, AccountJson.Web);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TwoFactorReply>(AccountJson.Web))!;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient browser, ExternalCodeBody code) =>
        browser.PostAsJsonAsync(CodeRoute, code, AccountJson.Web);

    /// <summary>What a code is answered: Identity's word for a no, or <see cref="SignedIn"/>.</summary>
    private static async Task<string> AnswerAsync(HttpClient browser, ExternalCodeBody code)
    {
        using var response = await SendAsync(browser, code);
        if (response.StatusCode == HttpStatusCode.OK) return SignedIn;
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(AccountJson.Web);
        return problem!.Detail!;
    }

    /// <summary>Whether the account is locked now.</summary>
    private static async Task<bool> IsLockedAsync(Person person)
    {
        await using var db = Open(Database);
        var until = await db.Users.Where(user => user.Id == person.UserId).Select(user => user.LockoutEnd)
            .SingleAsync();
        return until > DateTimeOffset.UtcNow;
    }

    /// <summary>Whether this browser holds a sign-in.</summary>
    private static async Task<bool> IsSignedInAsync(HttpClient browser)
    {
        using var me = await browser.GetAsync("/account/me");
        return me.StatusCode == HttpStatusCode.OK;
    }

    /// <summary>How many wrong codes the account has against it.</summary>
    private static async Task<int> WrongCodesAsync(Person person)
    {
        await using var db = Open(Database);
        return await db.Users.Where(user => user.Id == person.UserId).Select(user => user.AccessFailedCount)
            .SingleAsync();
    }

    /// <summary>The code this kind of second step takes, right or wrong.</summary>
    private static ExternalCodeBody CodeOf(bool recovery, string code) => recovery
        ? new ExternalCodeBody(TwoFactorRecoveryCode: code)
        : new ExternalCodeBody(TwoFactorCode: code);

    [Test]
    public async Task AnAccountWithTwoSteps_IsStillAskedForItsCode()
    {
        var person = await SetUpAsync("asked");
        using var browser = _host.NewBrowser();
        using var other = _host.NewBrowser();

        using var back = await ComeBackAsync(browser, person.Google);
        using var toAnotherSite = await ComeBackAsync(other, person.Google, "//evil.test");

        bool signedIn = await IsSignedInAsync(browser);
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/login?step=code&returnUrl=%2Fgesels"));
            Assert.That(toAnotherSite.Headers.Location?.ToString(), Is.EqualTo("/login?step=code&returnUrl=%2F"));
            Assert.That(signedIn, Is.False);
        });
    }

    /// <summary>The right code signs in, and the next sign-in in the same browser asks for one again.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task TheRightCode_SignsIn_AndTheNextSignInAsksAgain(bool recovery)
    {
        var person = await SetUpAsync($"right-{recovery}");
        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, person.Google);

        using var entered = await SendAsync(browser,
            CodeOf(recovery, recovery ? person.RecoveryCode : Totp.Now(person.Key)));

        bool signedIn = await IsSignedInAsync(browser);
        using var left = await browser.PostAsync("/account/logout", null);
        using var again = await ComeBackAsync(browser, person.Google);
        Assert.Multiple(() =>
        {
            Assert.That(entered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(signedIn, Is.True);
            Assert.That(again.Headers.Location?.ToString(), Does.Contain("step=code"));
        });
    }

    /// <summary>
    /// A browser where the password and a code signed in is remembered by Identity, for the provider as for the
    /// password.
    /// </summary>
    [Test]
    public async Task ABrowserThePasswordSignInRemembers_IsNotAskedAgain()
    {
        var person = await SetUpAsync("remembered");
        using var browser = _host.NewBrowser();
        var login = new LoginBody(person.Google.Email!, "Long-enough-1", TwoFactorCode: Totp.Now(person.Key));
        using var signedIn = await browser.PostAsJsonAsync("/account/login?useCookies=true", login, AccountJson.Web);
        using var left = await browser.PostAsync("/account/logout", null);

        using var back = await ComeBackAsync(browser, person.Google);

        Assert.That(signedIn.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/gesels"));
    }

    [Test]
    public async Task ARecoveryCode_SignsInOnce()
    {
        var person = await SetUpAsync("once");
        using var first = _host.NewBrowser();
        using var second = _host.NewBrowser();
        using var one = await ComeBackAsync(first, person.Google);
        using var two = await ComeBackAsync(second, person.Google);

        using var entered = await SendAsync(first, CodeOf(recovery: true, person.RecoveryCode));
        using var spent = await SendAsync(second, CodeOf(recovery: true, person.RecoveryCode));

        Assert.Multiple(() =>
        {
            Assert.That(entered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(spent.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>A wrong code of either kind signs nobody in, says so, and counts.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AWrongCode_DoesNotSignIn_AndCounts(bool recovery)
    {
        var person = await SetUpAsync($"wrong-{recovery}");
        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, person.Google);

        using var refused = await SendAsync(browser, CodeOf(recovery, Wrong));

        string said = await refused.Content.ReadAsStringAsync();
        bool signedIn = await IsSignedInAsync(browser);
        int counted = await WrongCodesAsync(person);
        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(said, Does.Contain("\"detail\":\"Failed\""));
            Assert.That(signedIn, Is.False);
            Assert.That(counted, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// The fifth wrong code of either kind locks the account, and then a right code of either kind waits too, and so
    /// does the provider.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task WrongCodes_LockTheAccount(bool recovery)
    {
        var person = await SetUpAsync($"locked-{recovery}");
        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, person.Google);

        string last = "";
        for (int i = 0; i < 5; i++)
        {
            using var refused = await SendAsync(browser, CodeOf(recovery, Wrong));
            last = await refused.Content.ReadAsStringAsync();
        }

        using var app = await SendAsync(browser, CodeOf(recovery: false, Totp.Now(person.Key)));
        using var spare = await SendAsync(browser, CodeOf(recovery: true, person.RecoveryCode));
        using var again = await ComeBackAsync(browser, person.Google);
        string appSaid = await app.Content.ReadAsStringAsync(), spareSaid = await spare.Content.ReadAsStringAsync();
        bool signedIn = await IsSignedInAsync(browser);
        Assert.Multiple(() =>
        {
            Assert.That(last, Does.Contain("LockedOut"), "the fifth wrong code says so");
            Assert.That(appSaid, Does.Contain("LockedOut"));
            Assert.That(spareSaid, Does.Contain("LockedOut"));
            Assert.That(again.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
            Assert.That(signedIn, Is.False);
        });
    }

    /// <summary>
    /// Wrong codes that arrive together are counted one by one: four are told no, the fifth locks the account, and
    /// every other one, and a right code after them, finds it locked.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task WrongCodesSentAtOnce_EachCount(bool recovery)
    {
        var person = await SetUpAsync($"at-once-{recovery}");
        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, person.Google);

        string[] said = await Task.WhenAll(Enumerable.Range(0, 30)
            .Select(_ => AnswerAsync(browser, CodeOf(recovery, Wrong))));

        string right = await AnswerAsync(browser,
            CodeOf(recovery, recovery ? person.RecoveryCode : Totp.Now(person.Key)));
        int counted = await WrongCodesAsync(person);
        bool locked = await IsLockedAsync(person);
        Assert.Multiple(() =>
        {
            Assert.That(said.Count(answer => answer == "Failed"), Is.EqualTo(4), "each of these was checked");
            Assert.That(said.Count(answer => answer == "LockedOut"), Is.EqualTo(26));
            Assert.That(counted, Is.Zero, "the count starts again once the account is locked");
            Assert.That(locked, Is.True);
            Assert.That(right, Is.EqualTo("LockedOut"));
        });
    }

    /// <summary>Two instances of the host on one database keep one count between them.</summary>
    [Test]
    public async Task WrongCodesSentAtOnce_ToTwoInstances_ShareOneCount()
    {
        var person = await SetUpAsync("two-instances");
        await using var other = await AccountsTestHost.StartAsync(Database, map: Map);
        using var here = _host.NewBrowser();
        using var there = other.NewBrowser();
        using var one = await ComeBackAsync(here, person.Google);
        using var two = await ComeBackAsync(there, person.Google);

        string[] said = await Task.WhenAll(Enumerable.Range(0, 30)
            .Select(i => AnswerAsync(i % 2 == 0 ? here : there, CodeOf(recovery: i % 4 < 2, Wrong))));

        bool locked = await IsLockedAsync(person);
        Assert.Multiple(() =>
        {
            Assert.That(said.Count(answer => answer == "Failed"), Is.EqualTo(4));
            Assert.That(said.Count(answer => answer == "LockedOut"), Is.EqualTo(26));
            Assert.That(locked, Is.True);
        });
    }

    /// <summary>After four mistakes the right code still signs in, and the count starts again.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ARightCode_AfterMistakes_SignsIn(bool recovery)
    {
        var person = await SetUpAsync($"mistakes-{recovery}");
        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, person.Google);
        for (int i = 0; i < 4; i++) await AnswerAsync(browser, CodeOf(recovery, Wrong));

        string right = await AnswerAsync(browser,
            CodeOf(recovery, recovery ? person.RecoveryCode : Totp.Now(person.Key)));

        bool signedIn = await IsSignedInAsync(browser);
        int counted = await WrongCodesAsync(person);
        Assert.Multiple(() =>
        {
            Assert.That(right, Is.EqualTo(SignedIn));
            Assert.That(signedIn, Is.True);
            Assert.That(counted, Is.Zero);
        });
    }

    /// <summary>A right code signs in, also when a few wrong ones arrive with it.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ARightCode_AmongWrongOnes_SignsIn(bool recovery)
    {
        var person = await SetUpAsync($"among-{recovery}");
        using var browser = _host.NewBrowser();
        using var other = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, person.Google);
        using var elsewhere = await ComeBackAsync(other, person.Google);

        var wrong = Enumerable.Range(0, 4).Select(_ => AnswerAsync(other, CodeOf(recovery, Wrong))).ToList();
        string right = await AnswerAsync(browser,
            CodeOf(recovery, recovery ? person.RecoveryCode : Totp.Now(person.Key)));
        await Task.WhenAll(wrong);

        bool signedIn = await IsSignedInAsync(browser);
        Assert.That(right, Is.EqualTo(SignedIn));
        Assert.That(signedIn, Is.True);
    }

    /// <summary>One recovery code sent from several browsers together signs one of them in.</summary>
    [Test]
    public async Task ARecoveryCode_SentTwiceAtOnce_SignsInOnce()
    {
        var person = await SetUpAsync("once-at-once");
        var browsers = Enumerable.Range(0, 4).Select(_ => _host.NewBrowser()).ToList();
        foreach (var browser in browsers) using (await ComeBackAsync(browser, person.Google)) { }

        string[] said = await Task.WhenAll(browsers
            .Select(browser => AnswerAsync(browser, CodeOf(recovery: true, person.RecoveryCode))));

        browsers.ForEach(browser => browser.Dispose());
        Assert.That(said, Is.EquivalentTo(new[] { SignedIn, "Failed", "Failed", "Failed" }));
    }

    /// <summary>An empty box is asked again, and is no wrong code.</summary>
    [Test]
    public async Task NoCode_IsAskedForAgain_AndCountsNothing()
    {
        var person = await SetUpAsync("empty");
        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, person.Google);

        using var refused = await SendAsync(browser, new ExternalCodeBody(TwoFactorCode: ""));

        string said = await refused.Content.ReadAsStringAsync();
        int counted = await WrongCodesAsync(person);
        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(said, Does.Contain("RequiresTwoFactor"));
            Assert.That(counted, Is.Zero);
        });
    }

    /// <summary>A code from a browser no provider sent back names nobody, right as it is.</summary>
    [Test]
    public async Task ACode_WithNoSignInUnderWay_IsRefused()
    {
        var person = await SetUpAsync("nobody");
        using var browser = _host.NewBrowser();

        using var refused = await SendAsync(browser, CodeOf(recovery: false, Totp.Now(person.Key)));

        string said = await refused.Content.ReadAsStringAsync();
        bool signedIn = await IsSignedInAsync(browser);
        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(said, Does.Contain("\"detail\":\"Failed\""));
            Assert.That(signedIn, Is.False);
        });
    }

    /// <summary>One test's person: their id, what Google says of them, their app's key and a recovery code.</summary>
    private sealed record Person(string UserId, ScriptedAnswer Google, string Key, string RecoveryCode);
}
