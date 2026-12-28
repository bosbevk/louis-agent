using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Operators.WayBack;

/// <summary>
/// An operator who lost their phone puts an app on a new one after a recovery code. Until its first code is right they
/// keep what they had, so walking away in the middle locks nobody out. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
[Category("Integration")]
public class NewAppTests
{
    private const string Database = "louis_agent_test_new_app";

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
    /// They leave with the new app half set up, and the time runs out: the old app and the codes that are left still
    /// sign in, and the code that was used doesn't.
    /// </summary>
    [Test]
    public async Task WhoeverWalksAway_KeepsWhatTheyHad()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, recoveryCode: codes.RecoveryCodes![0]);
        var proposed = await ProposeAsync(browser);

        _host.Clock.Advance(TimeSpan.FromMinutes(61));
        using var late = await ConfirmAsync(browser, proposed);

        Assert.That(await late.AsksForTheStepAsync(), Is.True);
        using var other = _host.OpenBrowser(WorkshopAddress);
        using var spent = await other.TrySignInAsync(person, recoveryCode: codes.RecoveryCodes[0]);
        using var next = await other.TrySignInAsync(person, recoveryCode: codes.RecoveryCodes[1]);
        await other.SignInAsync(person, Totp.Now(codes.SharedKey));
        Assert.That((spent.StatusCode, next.StatusCode),
            Is.EqualTo((HttpStatusCode.Unauthorized, HttpStatusCode.OK)));
        Assert.That(await other.AskAdminAsync(), Is.EqualTo(SecondSteps.LetIn));
    }

    /// <summary>
    /// With the first code the way back is over: they are still signed in, with nothing of the operator's open, until
    /// they sign in with the new app. The old one signs nobody in.
    /// </summary>
    [Test]
    public async Task TheFirstCode_EndsTheWayBack()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, recoveryCode: codes.RecoveryCodes![0]);
        var proposed = await ProposeAsync(browser);

        using var confirmed = await ConfirmAsync(browser, proposed);
        confirmed.EnsureSuccessStatusCode();
        string setUp = await browser.AskAdminAsync();
        using var more = await browser.TryChangeCodeAsync(new TwoFactorBody(Enable: false));
        string me = (await browser.ReadMeAsync()).GetProperty("userId").GetString()!;

        using var other = _host.OpenBrowser(WorkshopAddress);
        using var withTheOld = await other.TrySignInAsync(person, Totp.Now(codes.SharedKey));
        await other.SignInAsync(person, Totp.Now(proposed.SharedKey));
        Assert.That((setUp, me), Is.EqualTo((SecondSteps.NotThere, person)));
        Assert.That(await more.AsksForTheStepAsync(), Is.True);
        Assert.That(withTheOld.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await other.AskAdminAsync(), Is.EqualTo(SecondSteps.LetIn));
        Assert.That(ReadNotices(person), Has.Count.EqualTo(2).And.Some.Contains("recovery-code-used")
            .And.Some.Contains("code-turned-on"));
    }

    /// <summary>
    /// The sign-in that changed the app carries on, as with every change of a second step: this one did the old app's
    /// code, so the admin stays open and it can change the app once more.
    /// </summary>
    [Test]
    public async Task TheSignInThatChangedTheApp_CarriesOn()
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(codes.SharedKey));
        using var elsewhere = _host.OpenBrowser(WorkshopAddress);
        await elsewhere.SignInAsync(person, Totp.Now(codes.SharedKey));

        using var first = await ConfirmAsync(browser, await ProposeAsync(browser));
        string here = await browser.AskAdminAsync();
        using var second = await ConfirmAsync(browser, await ProposeAsync(browser));

        Assert.That((first.StatusCode, here, second.StatusCode),
            Is.EqualTo((HttpStatusCode.OK, SecondSteps.LetIn, HttpStatusCode.OK)));
        Assert.That(await elsewhere.AskAdminAsync(), Is.EqualTo(SecondSteps.NotThere), "the others are closed");
    }

    /// <summary>
    /// A proposal lasts as long as the way back does, whoever asked for it: also for a sign-in that may change the
    /// second step for longer.
    /// </summary>
    [TestCase(59, HttpStatusCode.OK)]
    [TestCase(61, HttpStatusCode.BadRequest)]
    public async Task AProposal_LastsAsLongAsTheWayBack(int minutes, HttpStatusCode expected)
    {
        var (person, codes) = await AddOperatorAsync();
        using var browser = _host.OpenBrowser(WorkshopAddress);
        await browser.SignInAsync(person, Totp.Now(codes.SharedKey));
        var proposed = await ProposeAsync(browser);

        _host.Clock.Advance(TimeSpan.FromMinutes(minutes));
        using var answer = await ConfirmAsync(browser, proposed);

        Assert.That(answer.StatusCode, Is.EqualTo(expected));
        if (expected != HttpStatusCode.OK)
            Assert.That(await answer.Content.ReadAsStringAsync(), Does.Contain("AuthenticatorProposalGone"));
    }

    /// <summary>One more operator with the app's code on: who, and their app's key and recovery codes.</summary>
    private async Task<(string Person, TwoFactorReply Codes)> AddOperatorAsync()
    {
        string person = $"person-{++_people}";
        await _host.AddPersonAsync(person, "operator");
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync(person);
        var codes = await browser.TurnCodeOnAsync();
        _host.NameOperators(person);
        return (person, codes);
    }

    private static async Task<AuthenticatorProposalReply> ProposeAsync(TenancyBrowser browser)
    {
        using var answer = await browser.SendAsync(HttpMethod.Post, "/account/authenticator");
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<AuthenticatorProposalReply>(AccountJson.Web))!;
    }

    /// <summary>Sends the proposal back with the code the new app shows now.</summary>
    private static Task<HttpResponseMessage> ConfirmAsync(TenancyBrowser browser,
        AuthenticatorProposalReply proposed) =>
        browser.SendAsync(HttpMethod.Post, "/account/authenticator/confirm",
            new ConfirmAuthenticatorBody(proposed.Proposal, Totp.Now(proposed.SharedKey)));

    /// <summary>What the log warned of about this person's account.</summary>
    private List<string> ReadNotices(string person) =>
        [.. _log.LinesFrom(LogLevel.Warning).Where(line => line.Contains($"operator's account {person}:"))];
}
