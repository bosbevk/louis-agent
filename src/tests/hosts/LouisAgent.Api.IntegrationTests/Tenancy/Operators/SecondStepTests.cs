using System.Net;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static LouisAgent.Api.IntegrationTests.Tenancy.Operators.SecondSteps;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Operators;

/// <summary>
/// What counts as the operator's second step: one that was done in this very sign-in, a short while ago, by a way the
/// account still has. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class SecondStepTests
{
    private const string Database = "louis_agent_test_second_step";

    private readonly DatabaseFaultInterceptor _fault = new();
    private TenancyHost _host = null!;
    private int _people;

    /// <summary>Starts the host with no operator yet: each test names its own, and changes nobody else's.</summary>
    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await DropAsync(Database);
        _host = await StartAsync(Database, operators: [], between: _fault);
    }

    /// <summary>Stops the host and drops the database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>
    /// A recovery code signs in, and doesn't open the operator's doors. From that sign-in the app is set up anew, and
    /// the new app's code opens them.
    /// </summary>
    [Test]
    public async Task ARecoveryCode_SignsIn_AndOnlyANewCodeOpensTheDoors()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);

        await browser.SignInAsync(person, recoveryCode: codes.RecoveryCodes![0]);
        string recovered = await browser.AskAdminAsync();
        string? said = OperatorIn(await browser.ReadMeAsync());
        await browser.ChangeCodeAsync(new TwoFactorBody(ResetSharedKey: true));
        var anew = await browser.TurnCodeOnAsync();
        await browser.SignInAsync(person, Totp.Now(anew.SharedKey));

        Assert.That((recovered, said), Is.EqualTo((NotThere, "second-step-needed")));
        Assert.That(anew.SharedKey, Is.Not.EqualTo(codes.SharedKey));
        Assert.That(await browser.AskAdminAsync(), Is.EqualTo(LetIn));
    }

    /// <summary>
    /// A second step belongs to the sign-in it was done in: the same person elsewhere, signed in without one, is let in
    /// nowhere by it.
    /// </summary>
    [Test]
    public async Task AStepInAnotherBrowser_DoesNotCountHere()
    {
        using var authenticator = new SoftwareAuthenticator();
        string person = await AddPersonAsync();
        using var there = _host.OpenBrowser(WorkshopAddress);
        await there.SignInAsync(person);
        string handle = await there.AddPasskeyAsync(authenticator, WorkshopAddress);
        _host.NameOperators(person);
        await there.SignInWithPasskeyAsync(authenticator, handle, WorkshopAddress);

        using var here = _host.OpenBrowser(WorkshopAddress);
        await here.SignInAsync(person);

        Assert.That(await there.AskAdminAsync(), Is.EqualTo(LetIn));
        Assert.That(await here.AskAdminAsync(), Is.EqualTo(NotThere));
    }

    /// <summary>
    /// At the operator's address every sign-in asks for the code, whoever it is. At a customers' address a browser is
    /// still remembered, for everybody the settings don't name.
    /// </summary>
    [Test]
    public async Task AtTheOperatorsAddress_NoBrowserIsRemembered()
    {
        string person = await AddPersonAsync();
        using var setUp = _host.OpenBrowser();
        await setUp.SignInAsync(person);
        var codes = await setUp.TurnCodeOnAsync();
        using var workshop = _host.OpenBrowser(WorkshopAddress);
        await workshop.SignInAsync(person, Totp.Now(codes.SharedKey));
        using var site = _host.OpenBrowser();
        await site.SignInAsync(person, Totp.Now(codes.SharedKey));

        using var asked = await workshop.TrySignInAsync(person);
        using var remembered = await site.TrySignInAsync(person);

        Assert.That(await asked.Content.ReadAsStringAsync(), Does.Contain("RequiresTwoFactor"));
        Assert.That(remembered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// The time of a second step stays its own when the sign-in is written again: by a choice of a tenant, by a first
    /// password, or by the cookie's own renewal.
    /// </summary>
    [Test]
    public async Task WritingTheSignInAgain_LeavesTheStepsTime()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(codes.SharedKey));

        _host.Clock.Advance(TimeSpan.FromHours(11));
        using var chosen = await browser.ChooseAsync("operator");
        await _host.ChangeAsync(async db => (await db.Users.FindAsync(person))!.PasswordHash = null);
        var body = new SetPasswordBody(Password);
        using var password = await browser.SendAsync(HttpMethod.Post, "/account/password", body);
        string before = await browser.AskAdminAsync();
        _host.Clock.Advance(TimeSpan.FromHours(2));
        string after = await browser.AskAdminAsync();

        Assert.Multiple(() =>
        {
            Assert.That(chosen.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(password.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((before, after), Is.EqualTo((LetIn, NotThere)));
        });
    }

    /// <summary>Whoever turns the app's code off again has one step left, and the doors close at once.</summary>
    [Test]
    public async Task TurningTheCodeOff_ClosesTheDoorsAtOnce()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(codes.SharedKey));
        string before = await browser.AskAdminAsync();

        await browser.ChangeCodeAsync(new TwoFactorBody(Enable: false));
        string after = await browser.AskAdminAsync();
        await browser.SignInAsync(person);

        Assert.That((before, after), Is.EqualTo((LetIn, NotThere)));
        Assert.That(await browser.AskAdminAsync(), Is.EqualTo(NotThere), "a password alone");
    }

    /// <summary>
    /// Turning the code off ends the key of the app it was for, whether the caller asked for a new one or not. Set up
    /// anew, the account takes the new app's code, which opens the operator's doors, and none of the old app's.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TurningTheCodeOff_EndsTheOldAppsKey(bool asksForANewKey)
    {
        var (person, old) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, recoveryCode: old.RecoveryCodes![0]);

        await browser.ChangeCodeAsync(new TwoFactorBody(Enable: false, ResetSharedKey: asksForANewKey));
        var anew = await browser.TurnCodeOnAsync();
        using var left = await browser.SendAsync(HttpMethod.Post, "/account/logout");
        using var refused = await browser.TrySignInAsync(person, Totp.Now(old.SharedKey));
        string withTheOld = await browser.AskAdminAsync();
        using var taken = await browser.TrySignInAsync(person, Totp.Now(anew.SharedKey));

        Assert.Multiple(() =>
        {
            Assert.That(left.IsSuccessStatusCode, Is.True, "signed out");
            Assert.That((refused.StatusCode, withTheOld), Is.EqualTo((HttpStatusCode.Unauthorized, Nobody)));
            Assert.That(taken.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
        Assert.That(await browser.AskAdminAsync(), Is.EqualTo(LetIn));
    }

    /// <summary>
    /// Turning the code off ends its recovery codes too: set up anew, the account hands out ten new ones, which sign
    /// in, and takes none of the old.
    /// </summary>
    [Test]
    public async Task TurningTheCodeOff_EndsTheOldRecoveryCodes()
    {
        var (person, old) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(old.SharedKey));

        var off = await browser.ChangeCodeAsync(new TwoFactorBody(Enable: false));
        var anew = await browser.TurnCodeOnAsync();
        using var refused = await browser.TrySignInAsync(person, recoveryCode: old.RecoveryCodes![0]);

        Assert.Multiple(() =>
        {
            Assert.That((off.RecoveryCodesLeft, anew.RecoveryCodes?.Count), Is.EqualTo((0, 10)));
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
        using var taken = await browser.TrySignInAsync(person, recoveryCode: anew.RecoveryCodes![0]);
        Assert.That(taken.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// Whoever turns the code off is still signed in there after it. Another sign-in of theirs closes the operator's
    /// doors at once, and has ended when Identity next looks at the account, half an hour later at most.
    /// </summary>
    [Test]
    public async Task TurningTheCodeOff_EndsTheOtherSignIns()
    {
        var (person, codes) = await AddOperatorAsync();
        using var there = _host.OpenBrowser(WorkshopAddress);
        await there.SignInAsync(person, Totp.Now(codes.SharedKey));
        string before = await there.AskAdminAsync();
        using var here = _host.OpenBrowser(WorkshopAddress);
        await here.SignInAsync(person, Totp.Now(codes.SharedKey));

        await here.ChangeCodeAsync(new TwoFactorBody(Enable: false, ResetSharedKey: true));
        string atOnce = await there.AskAdminAsync();
        using var hereAfter = await here.SendAsync(HttpMethod.Get, "/account/me");
        _host.Clock.Advance(TimeSpan.FromMinutes(31));
        using var thereLater = await there.SendAsync(HttpMethod.Get, "/account/me");

        Assert.Multiple(() =>
        {
            Assert.That((before, atOnce), Is.EqualTo((LetIn, NotThere)));
            Assert.That(hereAfter.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(thereLater.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>A passkey taken off the account ends what it opened, at once, on its own device too.</summary>
    [Test]
    public async Task TakingThePasskeyOff_ClosesTheDoorsAtOnce()
    {
        using var authenticator = new SoftwareAuthenticator();
        string person = await AddPersonAsync();
        using var lost = _host.OpenBrowser(WorkshopAddress);
        await lost.SignInAsync(person);
        string handle = await lost.AddPasskeyAsync(authenticator, WorkshopAddress);
        string key = (await lost.TurnCodeOnAsync()).SharedKey;
        _host.NameOperators(person);
        await lost.SignInWithPasskeyAsync(authenticator, handle, WorkshopAddress);
        string before = await lost.AskAdminAsync();

        using var here = _host.OpenBrowser(WorkshopAddress);
        await here.SignInAsync(person, Totp.Now(key));
        using var removed = await here.SendAsync(HttpMethod.Delete, $"/account/passkeys/{authenticator.CredentialId}");

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That((before, await lost.AskAdminAsync()), Is.EqualTo((LetIn, NotThere)));
    }

    /// <summary>
    /// A passkey that only felt a touch signs nobody in. On a host that takes such ones no passkey counts as a second
    /// step, since Identity doesn't say then which of the two it was.
    /// </summary>
    [Test]
    public async Task APasskeyThatOnlyFeltATouch_IsNoSecondStep()
    {
        using var authenticator = new SoftwareAuthenticator { ChecksThePerson = false };
        string person = await AddPersonAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person);
        string handle = await browser.AddPasskeyAsync(authenticator, WorkshopAddress);
        _host.NameOperators(person);
        var identity = _host.Services.GetRequiredService<IOptions<IdentityPasskeyOptions>>().Value;
        string? asked = identity.UserVerificationRequirement;

        Assert.That(() => browser.SignInWithPasskeyAsync(authenticator, handle, WorkshopAddress),
            Throws.TypeOf<HttpRequestException>().With.Message.Contains("401"));
        identity.UserVerificationRequirement = "preferred";
        try
        {
            await browser.SignInWithPasskeyAsync(authenticator, handle, WorkshopAddress);
        }
        finally
        {
            identity.UserVerificationRequirement = asked;
        }

        Assert.That(await browser.AskAdminAsync(), Is.EqualTo(NotThere));
    }

    /// <summary>A new password ends every other sign-in's way in at once, whatever step it was made with.</summary>
    [Test]
    public async Task ANewPassword_ClosesTheDoorsAtOnce()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(codes.SharedKey));
        string before = await browser.AskAdminAsync();

        using var changed = await browser.SendAsync(HttpMethod.Post, "/account/manage/info",
            new InfoBody(NewPassword: "Another-one-2", OldPassword: Password));

        Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((before, await browser.AskAdminAsync()), Is.EqualTo((LetIn, NotThere)));
    }

    /// <summary>
    /// A sign-in through somebody else is one step, whatever that provider asked; together with the app's code it is
    /// two.
    /// </summary>
    [Test]
    public async Task AProvidersSignIn_CountsOnlyWithTheCode()
    {
        string person = await AddPersonAsync();
        using var one = _host.OpenBrowser(WorkshopAddress);
        await one.SignInAsync(person);
        var google = await LinkGoogleAsync(one, person);
        _host.NameOperators(person);
        await one.ComeBackAsync(google);

        var (other, codes) = await AddOperatorAsync();
        using var two = _host.OpenBrowser(WorkshopAddress);
        await two.SignInAsync(other, Totp.Now(codes.SharedKey));
        google = await LinkGoogleAsync(two, other);
        await two.ComeBackAsync(google);
        using var entered = await two.SendAsync(HttpMethod.Post, "/account/external/code",
            new ExternalCodeBody(TwoFactorCode: Totp.Now(codes.SharedKey)));

        Assert.That(entered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await one.AskAdminAsync(), await two.AskAdminAsync()), Is.EqualTo((NotThere, LetIn)));
    }

    /// <summary>A sign-in made at a customers' address, second step and all, is none at the operator's.</summary>
    [Test]
    public async Task ASignInFromACustomersAddress_IsNoneHere()
    {
        var (person, codes) = await AddOperatorAsync();
        using var site = _host.OpenBrowser();
        await site.SignInAsync(person, Totp.Now(codes.SharedKey));
        using var workshop = _host.OpenBrowser(WorkshopAddress);

        workshop.SignIn = site.SignIn!;

        Assert.That(await workshop.AskAdminAsync(), Is.EqualTo(Nobody));
    }

    /// <summary>
    /// A database that fails while it is asked about the operator lets nobody in, and the host goes on: the next call
    /// is answered as ever.
    /// </summary>
    [Test]
    public async Task ADatabaseThatFails_LetsNobodyIn_AndTheHostGoesOn()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(codes.SharedKey));

        _fault.IsFailing = true;
        try
        {
            // The test server throws at the test what a real one answers with a 500.
            Assert.That(() => browser.AskAdminAsync(), Throws.TypeOf<InvalidDataException>());
        }
        finally
        {
            _fault.IsFailing = false;
        }

        Assert.That(await browser.AskAdminAsync(), Is.EqualTo(LetIn));
    }

    /// <summary>
    /// Adds one more person to the operator's tenant, with a password alone. The settings name them once their test has
    /// set up what it needs, since from then on a password alone changes no second step.
    /// </summary>
    private async Task<string> AddPersonAsync()
    {
        string person = $"operator-{++_people}";
        await _host.AddPersonAsync(person, "operator");
        return person;
    }

    /// <summary>Adds one more operator, with the app's code on: who, and their app's key and recovery codes.</summary>
    private async Task<(string Person, TwoFactorReply Codes)> AddOperatorAsync()
    {
        string person = await AddPersonAsync();
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync(person);
        var codes = await browser.TurnCodeOnAsync();
        _host.NameOperators(person);
        return (person, codes);
    }

    /// <summary>What Google says of a person who linked it to their account from this browser.</summary>
    private static async Task<ScriptedAnswer> LinkGoogleAsync(TenancyBrowser browser, string person)
    {
        var google = new ScriptedAnswer("google", $"key-of-{person}", EmailOf(person));
        await browser.ComeBackAsync(google with { Xsrf = person }, "&link=true");
        return google;
    }
}
