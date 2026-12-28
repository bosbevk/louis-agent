using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Accounts.IntegrationTests.Endpoints.Passkeys;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;

/// <summary>
/// A new authenticator app is only proposed until its first code is right: until then the old app and the recovery
/// codes stay, and then they end together. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class AuthenticatorTests
{
    private const string Database = "puls_accounts_test_authenticator";
    private const string Password = "Long-enough-1";

    /// <summary>What <see cref="ConfirmAsync"/> says of a code that put the new app on the account.</summary>
    private const string Confirmed = "confirmed";

    private const string WrongCode = "AuthenticatorCodeWrong";
    private const string NoProposal = "AuthenticatorProposalGone";
    private const string Locked = "LockedOut";

    private readonly BeforeACommandInterceptor _commands = new();
    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, between: _commands);
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    [TearDown]
    public void LetEveryCommandThrough() => _commands.Before = null;

    /// <summary>Asked for as often as they like, a proposal leaves the account's every row as it was.</summary>
    [Test]
    public async Task AProposal_KeepsNothing()
    {
        using var ann = await SetUpAsync("nothing");
        string before = await ReadRowsAsync(ann);

        var first = await ProposeAsync(ann);
        var second = await ProposeAsync(ann);

        Assert.Multiple(async () =>
        {
            Assert.That(first.SharedKey, Has.Length.EqualTo(32).And.Not.EqualTo(second.SharedKey));
            Assert.That(first.SharedKey, Is.Not.EqualTo(ann.Key));
            Assert.That(await ReadRowsAsync(ann), Is.EqualTo(before));
            Assert.That(await SignInAsync(ann, code: Totp.Now(ann.Key)), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await SignInAsync(ann, code: Totp.Now(first.SharedKey)),
                Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>
    /// The first code puts the new app in the old one's place, and gives ten new recovery codes; the old app, the old
    /// codes and the account's other sign-ins end with it.
    /// </summary>
    [Test]
    public async Task ItsFirstCode_PutsTheNewAppInTheOldOnesPlace()
    {
        using var ann = await SetUpAsync("replaced");
        var proposed = await ProposeAsync(ann);

        using var answer = await SendAsync(ann, new ConfirmAuthenticatorBody(proposed.Proposal,
            Totp.Now(proposed.SharedKey)));
        var now = (await answer.Content.ReadFromJsonAsync<TwoFactorReply>(AccountJson.Web))!;

        Assert.Multiple(async () =>
        {
            Assert.That(now.IsTwoFactorEnabled, Is.True);
            Assert.That(now.RecoveryCodes, Has.Count.EqualTo(10).And.None.AnyOf(ann.Codes.ToArray<object>()));
            Assert.That(now.RecoveryCodesLeft, Is.EqualTo(10));
            Assert.That(await SignInAsync(ann, code: Totp.Now(ann.Key)), Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(await SignInAsync(ann, recoveryCode: ann.Codes[0]), Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(await SignInAsync(ann, code: Totp.Now(proposed.SharedKey)), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await SignInAsync(ann, recoveryCode: now.RecoveryCodes![0]), Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>A wrong code changes nothing but the count of them, and the right one after it still works.</summary>
    [Test]
    public async Task AWrongFirstCode_LeavesTheOldApp_AndCounts()
    {
        using var ann = await SetUpAsync("wrong");
        var proposed = await ProposeAsync(ann);

        string wrong = await ConfirmAsync(ann, proposed.Proposal, "not-a-code");
        string ofTheOldApp = await ConfirmAsync(ann, proposed.Proposal, Totp.Now(ann.Key));

        Assert.That((wrong, ofTheOldApp), Is.EqualTo((WrongCode, WrongCode)));
        Assert.That((await ReadAsync(ann)).Wrong, Is.EqualTo(2));
        Assert.That(await SignInAsync(ann, code: Totp.Now(ann.Key)), Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await SignInAsync(ann, recoveryCode: ann.Codes[0]), Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await ConfirmAsync(ann, proposed.Proposal, Totp.Now(proposed.SharedKey)), Is.EqualTo(Confirmed));
    }

    /// <summary>Somebody with no app yet gets their first one the same way, a wrong code before it included.</summary>
    [Test]
    public async Task SomebodyWithNoApp_GetsTheirFirst()
    {
        const string email = "first@example.com";
        using var ann = new Person(email, _host.NewBrowser(), "", []);
        await _host.SignUpAsync(ann.Browser, email, Password);
        var proposed = await ProposeAsync(ann);

        string wrong = await ConfirmAsync(ann, proposed.Proposal, "not-a-code");
        var stillOff = await SignInAsync(ann);
        string right = await ConfirmAsync(ann, proposed.Proposal, Totp.Now(proposed.SharedKey));

        Assert.That((wrong, stillOff, right), Is.EqualTo((WrongCode, HttpStatusCode.OK, Confirmed)));
        Assert.That(await SignInAsync(ann), Is.EqualTo(HttpStatusCode.Unauthorized), "it asks for the code now");
        Assert.That(await SignInAsync(ann, code: Totp.Now(proposed.SharedKey)), Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// A proposal is for the person it was made for, as it was made, and for the account as it was: not for another
    /// person, not altered, not after a new password, and not twice.
    /// </summary>
    [TestCase("another person's")]
    [TestCase("altered")]
    [TestCase("no proposal")]
    [TestCase("after a new password")]
    [TestCase("used")]
    public async Task AProposal_IsGoodForOneChangeOfOnePerson(string which)
    {
        using var ann = await SetUpAsync($"one-{which.Replace(' ', '-').Replace('\'', '-')}");
        var proposed = await ProposeAsync(ann);
        string sent = proposed.Proposal;
        switch (which)
        {
            case "another person's":
                using (var ben = await SetUpAsync("ben")) proposed = await ProposeAsync(ben);
                sent = proposed.Proposal;
                break;
            case "altered":
                char middle = sent[sent.Length / 2];
                sent = sent[..(sent.Length / 2)] + (middle == 'A' ? 'B' : 'A') + sent[(sent.Length / 2 + 1)..];
                break;
            case "no proposal":
                sent = proposed.SharedKey;
                break;
            case "after a new password":
                using (var changed = await ann.Browser.PostAsJsonAsync("/account/manage/info",
                           new InfoBody(NewPassword: "Another-one-2", OldPassword: Password), AccountJson.Web))
                    changed.EnsureSuccessStatusCode();
                break;
            case "used":
                Assert.That(await ConfirmAsync(ann, sent, Totp.Now(proposed.SharedKey)), Is.EqualTo(Confirmed));
                break;
        }

        string before = await ReadRowsAsync(ann);
        Assert.That(await ConfirmAsync(ann, sent, Totp.Now(proposed.SharedKey)), Is.EqualTo(NoProposal));
        Assert.That(await ReadRowsAsync(ann), Is.EqualTo(before));
    }

    /// <summary>
    /// Wrong codes that arrive together count one by one, as at the sign-in: the fifth locks the account, and then no
    /// code is looked at, the right one neither.
    /// </summary>
    [Test]
    public async Task WrongCodesSentAtOnce_LockTheAccount()
    {
        using var ann = await SetUpAsync("guesses");
        var proposed = await ProposeAsync(ann);

        string[] said = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => ConfirmAsync(ann, proposed.Proposal, "not-a-code")));
        string right = await ConfirmAsync(ann, proposed.Proposal, Totp.Now(proposed.SharedKey));

        Assert.Multiple(async () =>
        {
            Assert.That(said.Count(answer => answer == WrongCode), Is.EqualTo(4));
            Assert.That(said.Count(answer => answer == Locked), Is.EqualTo(16));
            Assert.That(right, Is.EqualTo(Locked));
            Assert.That((await ReadAsync(ann)).LockedUntil, Is.GreaterThan(DateTimeOffset.UtcNow));
        });
    }

    /// <summary>
    /// Two confirmations at the same moment, of one proposal or of two: one is taken, its recovery codes are the
    /// account's, and the other hears that its proposal is over.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TwoConfirmationsAtOnce_OneIsTaken(bool isSameProposal)
    {
        using var ann = await SetUpAsync($"race-{isSameProposal}");
        var one = await ProposeAsync(ann);
        var other = isSameProposal ? one : await ProposeAsync(ann);

        var answers = await Task.WhenAll(new[] { one, other }.Select(async proposed =>
        {
            using var answer = await SendAsync(ann, new ConfirmAuthenticatorBody(proposed.Proposal,
                Totp.Now(proposed.SharedKey)));
            return (proposed.SharedKey, answer.StatusCode, Said: await answer.Content.ReadAsStringAsync());
        }));

        var taken = answers.Where(answer => answer.StatusCode == HttpStatusCode.OK).ToList();
        Assert.That(taken, Has.Count.EqualTo(1));
        Assert.That(answers.Except(taken).Single().Said, Does.Contain(NoProposal));
        string code = System.Text.Json.JsonSerializer.Deserialize<TwoFactorReply>(taken[0].Said, AccountJson.Web)!
            .RecoveryCodes![0];
        Assert.That(await SignInAsync(ann, code: Totp.Now(taken[0].SharedKey)), Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await SignInAsync(ann, recoveryCode: code), Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// A database that fails while the change is saved leaves the account whole, whichever save it is: the old app and
    /// its codes still sign in, and the same proposal can be confirmed after.
    /// </summary>
    [Test]
    public async Task ASaveThatFails_LeavesTheOldAppWhole([Values(1, 2)] int failing)
    {
        using var ann = await SetUpAsync($"fault-{failing}");
        var proposed = await ProposeAsync(ann);
        string before = await ReadRowsAsync(ann);
        int saves = 0;
        _commands.Before = command =>
            command.Contains("UPDATE [AspNetUsers]") && Interlocked.Increment(ref saves) == failing
                ? throw new InvalidDataException("The test's database doesn't save.")
                : Task.CompletedTask;

        bool isSaved = true;
        try
        {
            await ConfirmAsync(ann, proposed.Proposal, Totp.Now(proposed.SharedKey));
        }
        catch (DbUpdateException)
        {
            // The test server hands the host's own error on, where a real one answers 500.
            isSaved = false;
        }

        _commands.Before = null;
        Assert.That(isSaved, Is.EqualTo(saves < failing), "it failed where it was told to");
        if (isSaved) return;
        Assert.That(await ReadRowsAsync(ann), Is.EqualTo(before));
        Assert.That(await ConfirmAsync(ann, proposed.Proposal, Totp.Now(proposed.SharedKey)), Is.EqualTo(Confirmed));
    }

    /// <summary>No line of the log, down to its finest, holds a key, a proposal or a code.</summary>
    [Test]
    public async Task TheLog_HoldsNothingOfIt()
    {
        using var ann = await SetUpAsync("log");
        var proposed = await ProposeAsync(ann);
        string code = Totp.Now(proposed.SharedKey);

        await ConfirmAsync(ann, proposed.Proposal, "not-a-code");
        await ConfirmAsync(ann, proposed.SharedKey, code);
        using var answer = await SendAsync(ann, new ConfirmAuthenticatorBody(proposed.Proposal, code));
        var now = (await answer.Content.ReadFromJsonAsync<TwoFactorReply>(AccountJson.Web))!;
        await ConfirmAsync(ann, proposed.Proposal, code);

        string[] secrets = [proposed.SharedKey, proposed.Proposal, "not-a-code", ann.Key, .. now.RecoveryCodes!];
        var lines = _host.Log.LinesFrom(LogLevel.Trace);
        Assert.That(lines, Is.Not.Empty);
        Assert.That(secrets.Where(secret => lines.Any(line => line.Contains(secret))), Is.Empty);
    }

    [TestCase("authenticator")]
    [TestCase("authenticator/confirm")]
    public async Task ACallWithNobodySignedIn_IsTurnedAway(string route)
    {
        using var stranger = _host.PlainClient();

        using var answer = await stranger.PostAsJsonAsync($"/account/{route}",
            new ConfirmAuthenticatorBody("a", "123456"), AccountJson.Web);

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>Somebody signed in with the app's code on: their browser, that app's key and their codes.</summary>
    private async Task<Person> SetUpAsync(string name)
    {
        string email = $"{name}@example.com";
        var browser = _host.NewBrowser();
        await _host.SignUpAsync(browser, email, Password);
        var off = await ChangeCodeAsync(browser, new TwoFactorBody());
        var on = await ChangeCodeAsync(browser,
            new TwoFactorBody(Enable: true, TwoFactorCode: Totp.Now(off.SharedKey)));
        // Turning it on ended the sign-in it was done with.
        var login = new LoginBody(email, Password, Totp.Now(off.SharedKey));
        using var again = await browser.PostAsJsonAsync("/account/login?useCookies=true", login, AccountJson.Web);
        again.EnsureSuccessStatusCode();
        return new Person(email, browser, off.SharedKey, on.RecoveryCodes!);
    }

    private static async Task<TwoFactorReply> ChangeCodeAsync(HttpClient browser, TwoFactorBody body)
    {
        using var answer = await browser.PostAsJsonAsync("/account/manage/2fa", body, AccountJson.Web);
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<TwoFactorReply>(AccountJson.Web))!;
    }

    private static async Task<AuthenticatorProposalReply> ProposeAsync(Person person)
    {
        using var answer = await person.Browser.PostAsync("/account/authenticator", null);
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<AuthenticatorProposalReply>(AccountJson.Web))!;
    }

    private static Task<HttpResponseMessage> SendAsync(Person person, ConfirmAuthenticatorBody body) =>
        person.Browser.PostAsJsonAsync("/account/authenticator/confirm", body, AccountJson.Web);

    /// <summary>What a confirmation is answered, in one word.</summary>
    private static async Task<string> ConfirmAsync(Person person, string proposal, string code)
    {
        using var answer = await SendAsync(person, new ConfirmAuthenticatorBody(proposal, code));
        if (answer.StatusCode == HttpStatusCode.OK) return Confirmed;
        string said = await answer.Content.ReadAsStringAsync();
        return new[] { WrongCode, NoProposal, Locked }.FirstOrDefault(said.Contains) ?? said;
    }

    /// <summary>The status a sign-in gets in a browser that has none of theirs.</summary>
    private async Task<HttpStatusCode> SignInAsync(Person person, string? code = null, string? recoveryCode = null)
    {
        using var stranger = _host.PlainClient();
        using var answer = await stranger.PostAsJsonAsync("/account/login?useCookies=true",
            new LoginBody(person.Email, Password, code, recoveryCode), AccountJson.Web);
        return answer.StatusCode;
    }

    /// <summary>How many wrong codes the account has against it, and until when it is locked.</summary>
    private static async Task<(int Wrong, DateTimeOffset? LockedUntil)> ReadAsync(Person person)
    {
        await using var db = Open(Database);
        var user = await db.Users.SingleAsync(user => user.Email == person.Email);
        return (user.AccessFailedCount, user.LockoutEnd);
    }

    /// <summary>What the database holds of the account's sign-in, as one text.</summary>
    private static async Task<string> ReadRowsAsync(Person person)
    {
        await using var db = Open(Database);
        var user = await db.Users.SingleAsync(user => user.Email == person.Email);
        var kept = await db.UserTokens.Where(token => token.UserId == user.Id).OrderBy(token => token.Name)
            .Select(token => token.Name + "=" + token.Value).ToListAsync();
        return $"{user.TwoFactorEnabled} {user.SecurityStamp} {user.ConcurrencyStamp} {string.Join(' ', kept)}";
    }

    private sealed record Person(string Email, HttpClient Browser, string Key, IReadOnlyList<string> Codes)
        : IDisposable
    {
        public void Dispose() => Browser.Dispose();
    }
}
