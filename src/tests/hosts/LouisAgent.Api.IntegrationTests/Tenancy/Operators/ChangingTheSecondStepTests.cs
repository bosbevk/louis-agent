using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Accounts.IntegrationTests;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using LouisAgent.Accounts.Users;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static LouisAgent.Api.IntegrationTests.Tenancy.Operators.SecondSteps;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Operators;

/// <summary>
/// Who may change the second step of an operator's account: a sign-in that did one not long ago, or one with a recovery
/// code, which is the way back. Everybody else keeps changing their own. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
[Category("Integration")]
public class ChangingTheSecondStepTests
{
    private const string Database = "louis_agent_test_second_step_change";

    private readonly KeptLog _log = new();
    private TenancyHost _host = null!;
    private int _people;

    /// <summary>Starts the host with no operator yet: each test names its own.</summary>
    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await DropAsync(Database);
        _host = await StartAsync(Database, operators: [], log: _log);
    }

    /// <summary>Stops the host and drops the database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>
    /// A browser that was remembered while its person was a customer like any other asks for the code again once the
    /// settings name them, at a customers' address too.
    /// </summary>
    [Test]
    public async Task ABrowserRememberedBefore_AsksForTheCode()
    {
        var (person, codes) = await AddWithCodeAsync();
        using var site = _host.OpenBrowser();
        await site.SignInAsync(person, Totp.Now(codes.SharedKey));
        using var before = await site.TrySignInAsync(person);

        _host.NameOperators(person);
        using var after = await site.TrySignInAsync(person);

        Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), "remembered");
        Assert.That(await after.Content.ReadAsStringAsync(), Does.Contain("RequiresTwoFactor"));
    }

    /// <summary>
    /// From the browser an operator uses at a customers' address, the password alone leads to no second step, and so to
    /// no admin route.
    /// </summary>
    [Test]
    public async Task InAnOperatorsOwnBrowser_ThePasswordAlone_LeadsNowhere()
    {
        var (person, codes) = await AddWithCodeAsync();
        _host.NameOperators(person);
        using var site = _host.OpenBrowser();
        await site.SignInAsync(person, Totp.Now(codes.SharedKey));
        using var left = await site.SendAsync(HttpMethod.Post, "/account/logout");

        using var asked = await site.TrySignInAsync(person);
        string reached = await TryToReachTheAdminAsync(site, person);

        Assert.That((asked.StatusCode, reached), Is.EqualTo((HttpStatusCode.Unauthorized, Nobody)));
    }

    /// <summary>
    /// A sign-in with the password alone sets up no second step on an operator's account, with a passkey on it or with
    /// no second step at all, and so reaches no admin route.
    /// </summary>
    [Test]
    public async Task ThePasswordAlone_SetsUpNothing([Values] bool hasPasskey)
    {
        using var authenticator = new SoftwareAuthenticator();
        string person = await AddPersonAsync();
        if (hasPasskey) await AddPasskeyAsync(person, authenticator);
        _host.NameOperators(person);
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person);

        Assert.That(await TryToReachTheAdminAsync(browser, person), Is.EqualTo(NotThere));
    }

    /// <summary>
    /// Every sign-in that did no second step is refused each change, and told to sign in with one: with the password, a
    /// password that was just reset, or a provider.
    /// </summary>
    [Test]
    public async Task ASignInWithoutTheStep_IsRefusedEachChange([Values] bool hasPasskey,
        [Values("password", "reset", "provider")] string way)
    {
        using var authenticator = new SoftwareAuthenticator();
        string person = await AddPersonAsync();
        if (hasPasskey) await AddPasskeyAsync(person, authenticator);
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person);
        var google = new ScriptedAnswer("google", $"key-of-{person}", EmailOf(person));
        await browser.ComeBackAsync(google with { Xsrf = person }, "&link=true");
        string key = (await browser.ChangeCodeAsync(new TwoFactorBody())).SharedKey;
        _host.NameOperators(person);

        if (way == "reset") await ResetPasswordAsync(browser, person);
        if (way == "provider") await browser.ComeBackAsync(google);
        else await browser.SignInAsync(person);

        Assert.That(await ListAcceptedAsync(browser, Totp.Now(key), authenticator.CredentialId), Is.Empty);
        Assert.That(OperatorIn(await browser.ReadMeAsync()), Is.EqualTo("second-step-needed"), "still signed in");
    }

    /// <summary>
    /// A sign-in with the app's code changes the second step: it adds a passkey, renews the recovery codes, and turns
    /// the code off and sets it up anew, one after the other, the passkey staying where it is.
    /// </summary>
    [Test]
    public async Task ASignInWithTheCode_ChangesIt()
    {
        using var authenticator = new SoftwareAuthenticator();
        var (person, codes) = await AddWithCodeAsync();
        _host.NameOperators(person);
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(codes.SharedKey));

        await browser.AddPasskeyAsync(authenticator, WorkshopAddress);
        var renewed = await browser.ChangeCodeAsync(new TwoFactorBody(ResetRecoveryCodes: true));
        await browser.ChangeCodeAsync(new TwoFactorBody(Enable: false, ResetSharedKey: true));
        _host.Clock.Advance(TimeSpan.FromMinutes(45));
        var anew = await browser.TurnCodeOnAsync();
        await browser.SignInAsync(person, Totp.Now(anew.SharedKey));

        Assert.That(renewed.RecoveryCodes, Has.Count.EqualTo(10));
        Assert.That(await browser.AskAdminAsync(), Is.EqualTo(LetIn));
    }

    /// <summary>A sign-in with a passkey changes the second step too: it sets up the app's code beside it.</summary>
    [Test]
    public async Task ASignInWithAPasskey_ChangesIt()
    {
        using var authenticator = new SoftwareAuthenticator();
        string person = await AddPersonAsync();
        string handle = await AddPasskeyAsync(person, authenticator);
        _host.NameOperators(person);
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInWithPasskeyAsync(authenticator, handle, WorkshopAddress);

        var codes = await browser.TurnCodeOnAsync();

        Assert.That(codes.IsTwoFactorEnabled, Is.True);
    }

    /// <summary>
    /// A second step counts for a change as it does for the admin routes: not once it is old, and not once the password
    /// was changed from another browser.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AStepThatNoLongerCounts_ChangesNothing(bool isOld)
    {
        var (person, codes) = await AddWithCodeAsync();
        _host.NameOperators(person);
        using var there = _host.OpenBrowser(WorkshopAddress);
        await there.SignInAsync(person, Totp.Now(codes.SharedKey));
        using var here = _host.OpenBrowser(WorkshopAddress);
        await here.SignInAsync(person, Totp.Now(codes.SharedKey));

        if (isOld) _host.Clock.Advance(TimeSpan.FromHours(13));
        else await ChangePasswordAsync(here);
        using var refused = await there.TryChangeCodeAsync(new TwoFactorBody(Enable: false));

        Assert.That(await refused.AsksForTheStepAsync(), Is.True);
    }

    /// <summary>
    /// The way back from a recovery code to the operator's doors, with no other sign-in between: the code off, then the
    /// app set up anew three quarters of an hour later, with a passkey on the account or without one.
    /// </summary>
    [Test]
    public async Task ARecoveryCode_LeadsAllTheWayBack([Values] bool hasPasskey)
    {
        using var authenticator = new SoftwareAuthenticator();
        var (person, codes) = await AddWithCodeAsync();
        if (hasPasskey) await AddPasskeyAsync(person, authenticator, Totp.Now(codes.SharedKey));
        _host.NameOperators(person);
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, recoveryCode: codes.RecoveryCodes![0]);

        string recovered = await browser.AskAdminAsync();
        await browser.ChangeCodeAsync(new TwoFactorBody(Enable: false, ResetSharedKey: true));
        _host.Clock.Advance(TimeSpan.FromMinutes(45));
        var anew = await browser.TurnCodeOnAsync();
        string setUp = await browser.AskAdminAsync();
        await browser.SignInAsync(person, Totp.Now(anew.SharedKey));

        Assert.That((recovered, setUp), Is.EqualTo((NotThere, NotThere)), "it opens nothing itself");
        Assert.That(await browser.AskAdminAsync(), Is.EqualTo(LetIn));
    }

    /// <summary>
    /// A recovery code's sign-in changes the second step until a new one is set up, and by default for an hour at
    /// most; after that it is a sign-in like any other.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ARecoveryCode_IsForTheWayBackAlone(bool isSetUp)
    {
        var (person, codes) = await AddWithCodeAsync();
        _host.NameOperators(person);
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, recoveryCode: codes.RecoveryCodes![0]);

        if (isSetUp)
        {
            await browser.ChangeCodeAsync(new TwoFactorBody(Enable: false));
            await browser.TurnCodeOnAsync();
        }
        else _host.Clock.Advance(TimeSpan.FromMinutes(61));

        using var refused = await browser.TryChangeCodeAsync(new TwoFactorBody(Enable: false));
        Assert.That(await refused.AsksForTheStepAsync(), Is.True);
        Assert.That((await browser.ReadMeAsync()).GetProperty("userId").GetString(), Is.EqualTo(person));
    }

    /// <summary>
    /// <c>Accounts:RecoveryMaxAge</c> says how long the way back stays open: a shorter time closes it sooner, a longer
    /// one later.
    /// </summary>
    [TestCase("00:10:00", 11, true)]
    [TestCase("02:00:00", 61, false)]
    public async Task TheWayBack_StaysOpenAsLongAsTheSettingsSay(string setting, int minutes, bool isClosed)
    {
        var (person, codes) = await AddWithCodeAsync();
        _host.NameOperators(person);
        using var browser = _host.OpenBrowser(WorkshopAddress);
        var accounts = _host.Services.GetRequiredService<AccountsOptions>();
        accounts.RecoveryMaxAge = TimeSpan.Parse(setting, CultureInfo.InvariantCulture);
        try
        {
            await browser.SignInAsync(person, recoveryCode: codes.RecoveryCodes![0]);
            _host.Clock.Advance(TimeSpan.FromMinutes(minutes));
            using var answer = await browser.TryChangeCodeAsync(new TwoFactorBody(Enable: false));

            Assert.That(await answer.AsksForTheStepAsync(), Is.EqualTo(isClosed));
        }
        finally
        {
            // None given is the default again.
            accounts.RecoveryMaxAge = null;
        }
    }

    /// <summary>
    /// The log tells of every change of an operator's second step, and of a recovery code, by the account's id and what
    /// was done; it holds no code, no key and no address. Of anybody else's it says nothing.
    /// </summary>
    [Test]
    public async Task TheLog_TellsOfEachChange_AndHoldsNoSecret()
    {
        using var authenticator = new SoftwareAuthenticator();
        var (person, codes) = await AddWithCodeAsync();
        var beforeBeingNamed = ReadNotices(person);
        _host.NameOperators(person);
        using var browser = _host.OpenBrowser(WorkshopAddress);

        await browser.SignInAsync(person, recoveryCode: codes.RecoveryCodes![0]);
        await browser.ChangeCodeAsync(new TwoFactorBody(Enable: false, ResetSharedKey: true));
        var anew = await browser.TurnCodeOnAsync();
        await browser.SignInAsync(person, Totp.Now(anew.SharedKey));
        await browser.AddPasskeyAsync(authenticator, WorkshopAddress);
        var renewed = await browser.ChangeCodeAsync(new TwoFactorBody(ResetRecoveryCodes: true));
        using var removed =
            await browser.SendAsync(HttpMethod.Delete, $"/account/passkeys/{authenticator.CredentialId}");

        string[] secrets =
        [
            codes.SharedKey, anew.SharedKey, .. codes.RecoveryCodes, .. anew.RecoveryCodes!, .. renewed.RecoveryCodes!,
            authenticator.CredentialId, EmailOf(person)
        ];
        var said = ReadNotices(person);
        string[] expected =
        [
            "recovery-code-used", "code-turned-off", "code-turned-on", "passkey-added", "recovery-codes-renewed",
            "passkey-removed"
        ];
        Assert.Multiple(() =>
        {
            Assert.That(beforeBeingNamed, Is.Empty);
            Assert.That(said, Has.Count.EqualTo(expected.Length));
            foreach (var (line, change) in said.Zip(expected)) Assert.That(line, Does.Contain(change));
            Assert.That(secrets.Where(secret => said.Any(line => line.Contains(secret))), Is.Empty);
        });
    }

    /// <summary>What the log warned of about this person's account.</summary>
    private List<string> ReadNotices(string person) =>
        [.. _log.LinesFrom(LogLevel.Warning).Where(line => line.Contains($"operator's account {person}:"))];

    /// <summary>
    /// Tries each way from this sign-in to a second step of its own, the app's code and a passkey, signs in with what
    /// it got, and gives back what an admin route then answers.
    /// </summary>
    private async Task<string> TryToReachTheAdminAsync(TenancyBrowser browser, string person)
    {
        using var turnedOff = await browser.TryChangeCodeAsync(new TwoFactorBody(Enable: false, ResetSharedKey: true));
        string? key = turnedOff.IsSuccessStatusCode
            ? (await turnedOff.Content.ReadFromJsonAsync<TwoFactorReply>(AccountJson.Web))!.SharedKey
            : null;
        string code = key is null ? "000000" : Totp.Now(key);
        using var turnedOn = await browser.TryChangeCodeAsync(new TwoFactorBody(Enable: true, TwoFactorCode: code));

        using var workshop = _host.OpenBrowser(WorkshopAddress);
        using var signedIn = await workshop.TrySignInAsync(person, turnedOn.IsSuccessStatusCode ? code : null);
        return await workshop.AskAdminAsync();
    }

    /// <summary>
    /// Asks for each change there is, and gives back the ones that weren't refused with the words to sign in with a
    /// second step first.
    /// </summary>
    private static async Task<List<string>> ListAcceptedAsync(TenancyBrowser browser, string code, string passkey)
    {
        (string Name, HttpMethod Method, string Path, object? Body)[] changes =
        [
            ("the key read", HttpMethod.Post, "/account/manage/2fa", new TwoFactorBody()),
            ("codes renewed", HttpMethod.Post, "/account/manage/2fa", new TwoFactorBody(ResetRecoveryCodes: true)),
            ("code on", HttpMethod.Post, "/account/manage/2fa", new TwoFactorBody(Enable: true, TwoFactorCode: code)),
            ("code off", HttpMethod.Post, "/account/manage/2fa", new TwoFactorBody(Enable: false)),
            ("new app asked for", HttpMethod.Post, "/account/authenticator", null),
            ("new app confirmed", HttpMethod.Post, "/account/authenticator/confirm",
                new ConfirmAuthenticatorBody("a", code)),
            ("passkey asked for", HttpMethod.Post, "/account/passkeys/options", null),
            ("passkey added", HttpMethod.Post, "/account/passkeys", new PasskeyBody("{}", "Laptop")),
            ("passkey removed", HttpMethod.Delete, $"/account/passkeys/{passkey}", null)
        ];
        var accepted = new List<string>();
        foreach (var change in changes)
        {
            using var answer = await browser.SendAsync(change.Method, change.Path, change.Body);
            if (!await answer.AsksForTheStepAsync()) accepted.Add($"{change.Name}: {(int)answer.StatusCode}");
        }

        return accepted;
    }

    /// <summary>Gives this person a new password by the code a mail would bring; it is the tests' own again.</summary>
    private async Task ResetPasswordAsync(TenancyBrowser browser, string person)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AccountUser>>();
        string token = await users.GeneratePasswordResetTokenAsync((await users.FindByIdAsync(person))!);
        string code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        using var reset = await browser.SendAsync(HttpMethod.Post, "/account/resetPassword",
            new ResetPasswordBody(EmailOf(person), code, Password));
        reset.EnsureSuccessStatusCode();
    }

    /// <summary>Changes the password of whoever is signed in here.</summary>
    private static async Task ChangePasswordAsync(TenancyBrowser browser)
    {
        using var changed = await browser.SendAsync(HttpMethod.Post, "/account/manage/info",
            new InfoBody(NewPassword: "Another-one-2", OldPassword: Password));
        changed.EnsureSuccessStatusCode();
    }

    /// <summary>Adds one more person to the operator's tenant, whom the settings don't name yet.</summary>
    private async Task<string> AddPersonAsync()
    {
        string person = $"person-{++_people}";
        await _host.AddPersonAsync(person, "operator");
        return person;
    }

    /// <summary>Adds one more person, with the app's code on: who, and their app's key and recovery codes.</summary>
    private async Task<(string Person, TwoFactorReply Codes)> AddWithCodeAsync()
    {
        string person = await AddPersonAsync();
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync(person);
        return (person, await browser.TurnCodeOnAsync());
    }

    /// <summary>Puts a passkey for the operator's address on this person's account; its handle comes back.</summary>
    private async Task<string> AddPasskeyAsync(string person, SoftwareAuthenticator authenticator, string? code = null)
    {
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, code);
        return await browser.AddPasskeyAsync(authenticator, WorkshopAddress);
    }
}
