using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static LouisAgent.Accounts.IntegrationTests.ScriptedProvider;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints;

/// <summary>
/// Signing in through a provider, on a scripted one: a first sign-in with an email the provider proves makes a
/// confirmed account in the tenant, a second finds it, an account is joined only while its person is signed in, and
/// the last way in can't be taken away without a password. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class ExternalLoginTests
{
    private const string Database = "puls_accounts_test_external";
    private const string Password = "Long-enough-1";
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

    /// <summary>Who this browser is signed in as; nobody without the cookie.</summary>
    private static async Task<AccountInfo?> MeAsync(HttpClient browser)
    {
        using var me = await browser.GetAsync("/account/me");
        if (me.StatusCode == HttpStatusCode.Unauthorized) return null;
        return await me.Content.ReadFromJsonAsync<AccountInfo>(AccountJson.Web);
    }

    /// <summary>How many accounts have this email, and how many logins this id has.</summary>
    private static async Task<(int Accounts, int Logins)> KeptAsync(string email, string key)
    {
        await using var db = Open(Database);
        return (await db.Users.CountAsync(user => user.NormalizedEmail == email.ToUpperInvariant()),
            await db.UserLogins.CountAsync(login => login.ProviderKey == key));
    }

    /// <summary>Waits until a request to the fixture's database stands behind another one's lock.</summary>
    private static async Task SomeoneWaitsAsync()
    {
        await using var db = Open(Database);
        for (int i = 0; i < 200; i++)
        {
            int waiting = await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM sys.dm_exec_requests
                WHERE blocking_session_id <> 0 AND database_id = DB_ID()
                """).SingleAsync();
            if (waiting > 0) return;
            await Task.Delay(50);
        }

        Assert.Fail("no request waited for the first one's save");
    }

    /// <summary>Everything a browser is answered: the status, each header, and the body.</summary>
    private static async Task<string> WholeAnswerAsync(HttpResponseMessage answer)
    {
        var headers = answer.Headers.Concat(answer.Content.Headers)
            .Select(header => $"{header.Key}: {string.Join(" | ", header.Value)}");
        return $"{answer.StatusCode}\n{string.Join("\n", headers)}\n\n{await answer.Content.ReadAsStringAsync()}";
    }

    [Test, Order(1)]
    public async Task AFirstSignIn_MakesAConfirmedAccount_InTheOpenTenant_AndGoesBack()
    {
        var ann = ScriptedAnswer.Proving("google", "g-1", "ann@example.com") with { Name = "Ann Example" };
        using var back = await ComeBackAsync(_host.Client, ann);

        var me = await MeAsync(_host.Client);
        Assert.Multiple(() =>
        {
            Assert.That(back.StatusCode, Is.EqualTo(HttpStatusCode.Found));
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/gesels"));
            Assert.That(me!.Email, Is.EqualTo("ann@example.com"));
            Assert.That(me.TenantId, Is.EqualTo("home"));
            Assert.That(me.EmailConfirmed, Is.True);
            Assert.That(me.DisplayName, Is.EqualTo("Ann Example"));
            Assert.That(me.Logins, Is.EqualTo(new[] { "google" }));
            Assert.That(me.HasPassword, Is.False);
        });
    }

    [Test, Order(2)]
    public async Task TheLastWayIn_CannotBeUnlinked_WithoutAPassword()
    {
        using var refused = await _host.Client.DeleteAsync("/account/external/google");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await refused.Content.ReadAsStringAsync(), Does.Contain("last way into the account"));
    }

    [Test, Order(3)]
    public async Task APassword_CanBeSet_Once()
    {
        using var set = await _host.Client.PostAsJsonAsync("/account/password", new SetPasswordBody(Password),
            AccountJson.Web);
        using var again = await _host.Client.PostAsJsonAsync("/account/password", new SetPasswordBody("Other-pass-2"),
            AccountJson.Web);
        var me = await MeAsync(_host.Client);

        Assert.Multiple(() =>
        {
            Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(me!.HasPassword, Is.True);
        });
    }

    [Test, Order(4)]
    public async Task Linking_NeedsTheSamePerson_ThenAddsTheProvider()
    {
        var me = await MeAsync(_host.Client);
        var microsoft = new ScriptedAnswer("microsoft", "m-1", "ann@example.com", Xsrf: me!.UserId);

        using var others = await ComeBackAsync(_host.Client, microsoft with { Xsrf = "another-person" }, link: true);
        var before = await MeAsync(_host.Client);
        using var linked = await ComeBackAsync(_host.Client, microsoft, link: true);
        var after = await MeAsync(_host.Client);

        Assert.Multiple(() =>
        {
            Assert.That(others.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
            Assert.That(before!.Logins, Is.EqualTo(new[] { "google" }));
            Assert.That(linked.Headers.Location?.ToString(), Is.EqualTo("/profile"));
            Assert.That(after!.Logins, Is.EquivalentTo(new[] { "google", "microsoft" }));
        });
    }

    [Test, Order(5)]
    public async Task Unlinking_TakesTheProviderOff_WhenAnotherWayInRemains()
    {
        using var gone = await _host.Client.DeleteAsync("/account/external/microsoft");
        var after = await MeAsync(_host.Client);

        Assert.Multiple(() =>
        {
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(after!.Logins, Is.EqualTo(new[] { "google" }));
        });
    }

    [Test, Order(6)]
    public async Task ASecondSignIn_FindsTheAccount_AndAProviderWithoutAnEmail_IsRefused()
    {
        using var out1 = await _host.Client.PostAsync("/account/logout", null);
        using var again = await ComeBackAsync(_host.Client, new ScriptedAnswer("google", "g-1"), "//evil.test");
        var me = await MeAsync(_host.Client);
        using var out2 = await _host.Client.PostAsync("/account/logout", null);
        using var nobody = await ComeBackAsync(_host.Client, new ScriptedAnswer("google", "g-new"));

        Assert.Multiple(() =>
        {
            Assert.That(again.Headers.Location?.ToString(), Is.EqualTo("/"),
                "a known login signs in; the return address is checked");
            Assert.That(me!.Email, Is.EqualTo("ann@example.com"));
            Assert.That(nobody.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
        });
    }

    /// <summary>A provider this instance has no keys for has no challenge.</summary>
    [Test, Order(7)]
    public async Task TheChallenge_IsForConfiguredProvidersOnly()
    {
        using var plain = _host.PlainClient();

        using var missing = await plain.GetAsync("/account/external/google");

        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await using var db = Open(Database);
        Assert.That(await db.Users.CountAsync(), Is.EqualTo(1), "every sign-in above was Ann");
    }

    /// <summary>An email that has an account gets no login and no cookie: the person signs in to it first.</summary>
    [TestCase("google")]
    [TestCase("linkedin")]
    public async Task AKnownEmail_IsAskedToSignInFirst(string provider)
    {
        string email = $"known-{provider}@example.com", key = $"known-{provider}";
        using var theirs = _host.NewBrowser();
        await _host.SignUpAsync(theirs, email, Password);

        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser, ScriptedAnswer.Proving(provider, key, email));

        var me = await MeAsync(browser);
        var kept = await KeptAsync(email, key);
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(),
                Is.EqualTo($"/login?failed=sign-in-first&provider={provider}"));
            Assert.That(me, Is.Null, "no cookie was given");
            Assert.That(kept, Is.EqualTo((1, 0)), "the account is there, and no login was added to it");
        });
    }

    /// <summary>A provider that doesn't prove the email makes no account from it, whatever provider it is.</summary>
    [TestCase("google", "True")]
    [TestCase("linkedin", null)]
    [TestCase("microsoft", "True")]
    [TestCase("another", "True")]
    public async Task AnUnprovedEmail_MakesNoAccount(string provider, string? verified)
    {
        string email = $"new-{provider}@example.com", key = $"new-{provider}";
        using var browser = _host.NewBrowser();

        using var back = await ComeBackAsync(browser, new ScriptedAnswer(provider, key, email, Verified: verified));

        var me = await MeAsync(browser);
        var kept = await KeptAsync(email, key);
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo($"/login?failed=unproved&provider={provider}"));
            Assert.That(me, Is.Null, "no cookie was given");
            Assert.That(kept, Is.EqualTo((0, 0)));
        });
    }

    /// <summary>With an email the provider doesn't prove, the whole answer is one, account or no account.</summary>
    [TestCase("google")]
    [TestCase("linkedin")]
    [TestCase("microsoft")]
    public async Task AnUnprovedEmail_AnswersTheSameForKnownAndUnknown(string provider)
    {
        string email = $"same-{provider}@example.com";
        using var theirs = _host.NewBrowser();
        await _host.SignUpAsync(theirs, email, Password);
        using var one = _host.NewBrowser();
        using var other = _host.NewBrowser();

        using var known = await ComeBackAsync(one, new ScriptedAnswer(provider, $"same-1-{provider}", email));
        using var unknown = await ComeBackAsync(other,
            new ScriptedAnswer(provider, $"same-2-{provider}", $"nobody-{provider}@example.com"));

        string answer = await WholeAnswerAsync(known);
        Assert.That(answer, Is.EqualTo(await WholeAnswerAsync(unknown)));
        Assert.That(answer, Does.Contain("failed=unproved"));
        Assert.That(await KeptAsync(email, $"same-1-{provider}"), Is.EqualTo((1, 0)));
    }

    /// <summary>A first sign-in with an email its provider proves makes an account and signs in.</summary>
    [TestCase("google")]
    [TestCase("linkedin")]
    public async Task AProvedNewEmail_MakesAnAccount(string provider)
    {
        string email = $"proved-{provider}@example.com";
        using var browser = _host.NewBrowser();

        using var back = await ComeBackAsync(browser, ScriptedAnswer.Proving(provider, $"proved-{provider}", email));

        var me = await MeAsync(browser);
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/gesels"));
            Assert.That(me!.Email, Is.EqualTo(email));
            Assert.That(me.EmailConfirmed, Is.True);
        });
    }

    /// <summary>
    /// A new account that can't be kept whole isn't kept at all: the login's id is longer than its column, or the
    /// address has a character no account's can have.
    /// </summary>
    [TestCase("half@example.com", 200)]
    [TestCase("o'half@example.com", 20)]
    public async Task ALoginThatCannotBeKept_LeavesNoAccount(string email, int length)
    {
        string key = new('k', length);
        using var browser = _host.NewBrowser();

        using var back = await ComeBackAsync(browser, ScriptedAnswer.Proving("google", key, email));

        var me = await MeAsync(browser);
        var kept = await KeptAsync(email, key);
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
            Assert.That(me, Is.Null, "no cookie was given");
            Assert.That(kept, Is.EqualTo((0, 0)));
        });
    }

    /// <summary>
    /// When a new person's sign-in arrives twice together, the one that saves second goes to the sign-in page, and
    /// the first one's account is the only one.
    /// </summary>
    [TestCase("twice@example.com")]
    [TestCase("twice-other@example.com")]
    public async Task ANewPerson_WhoArrivesTwiceAtOnce_GetsOneAccount(string secondEmail)
    {
        const string email = "twice@example.com";
        string key = $"key-of-{secondEmail}";
        using var browser = _host.NewBrowser();
        await using var first = Open(Database);
        await first.Users.Where(user => user.Email == email).ExecuteDeleteAsync();

        // The first one's account and login are written but not yet kept, so the second can't see them.
        using var back = await first.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var saving = await first.Database.BeginTransactionAsync();
            var user = User(email);
            first.Users.Add(user);
            first.UserLogins.Add(new IdentityUserLogin<string>
            {
                LoginProvider = "google",
                ProviderKey = key,
                UserId = user.Id
            });
            await first.SaveChangesAsync();
            var second = ComeBackAsync(browser, ScriptedAnswer.Proving("google", key, secondEmail));
            await SomeoneWaitsAsync();
            await saving.CommitAsync();
            return await second;
        });

        var me = await MeAsync(browser);
        var kept = await KeptAsync(email, key);
        var other = await KeptAsync(secondEmail, key);
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
            Assert.That(me, Is.Null, "no cookie was given");
            Assert.That(kept, Is.EqualTo((1, 1)));
            Assert.That(other.Accounts, Is.EqualTo(secondEmail == email ? 1 : 0));
        });
    }

    /// <summary>
    /// A person who is signed in adds a provider whatever email it has, and then signs in with it elsewhere.
    /// </summary>
    [TestCase("microsoft")]
    [TestCase("google")]
    public async Task LinkedWhileSignedIn_IsAdded_AndALinkedLogin_SignsIn(string provider)
    {
        string email = $"linking-{provider}@example.com", key = $"linking-{provider}";
        using var theirs = _host.NewBrowser();
        await _host.SignUpAsync(theirs, email, Password);
        var me = await MeAsync(theirs);
        var answer = new ScriptedAnswer(provider, key, $"else-{provider}@example.com");

        using var linked = await ComeBackAsync(theirs, answer with { Xsrf = me!.UserId }, link: true);
        using var elsewhere = _host.NewBrowser();
        using var back = await ComeBackAsync(elsewhere, answer);

        var there = await MeAsync(elsewhere);
        Assert.Multiple(() =>
        {
            Assert.That(linked.Headers.Location?.ToString(), Is.EqualTo("/profile"));
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/gesels"));
            Assert.That(there!.UserId, Is.EqualTo(me.UserId));
            Assert.That(there.Logins, Is.EqualTo(new[] { provider }));
        });
    }

    /// <summary>A login we know whose account can't sign in now stops there, and starts no second account.</summary>
    [Test]
    public async Task AKnownLogin_WhoseAccountCannotSignIn_StopsThere()
    {
        using var first = _host.NewBrowser();
        using var made = await ComeBackAsync(first, ScriptedAnswer.Proving("google", "stopped", "stopped@example.com"));
        await using (var db = Open(Database))
            await db.Users.Where(user => user.Email == "stopped@example.com")
                .ExecuteUpdateAsync(user => user.SetProperty(u => u.EmailConfirmed, false));

        using var browser = _host.NewBrowser();
        using var back = await ComeBackAsync(browser,
            ScriptedAnswer.Proving("google", "stopped", "stopped-new@example.com"));

        var me = await MeAsync(browser);
        var kept = await KeptAsync("stopped-new@example.com", "stopped");
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
            Assert.That(me, Is.Null);
            Assert.That(kept, Is.EqualTo((0, 1)), "no new account, and the login is where it was");
        });
    }

    /// <summary>What a provider said is used for one answer, also when that answer was a no.</summary>
    [Test]
    public async Task WhatAProviderSaid_IsUsedOnce()
    {
        using var browser = _host.NewBrowser();

        using var first = await ComeBackAsync(browser, new ScriptedAnswer("microsoft", "once", "once@example.com"));
        using var second = await browser.GetAsync("/account/external/callback");

        Assert.That(first.Headers.Location?.ToString(), Does.Contain("failed=unproved"));
        Assert.That(second.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
    }

    /// <summary>An answer that doesn't say who the person is there is no sign-in.</summary>
    [Test]
    public async Task AnAnswerWithoutAnId_IsRefused()
    {
        using var browser = _host.NewBrowser();

        using var back = await ComeBackAsync(browser,
            ScriptedAnswer.Proving("google", "none", "no-id@example.com") with { Key = null });

        var me = await MeAsync(browser);
        var kept = await KeptAsync("no-id@example.com", "");
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/login?failed=external"));
            Assert.That(me, Is.Null);
            Assert.That(kept, Is.EqualTo((0, 0)));
        });
    }

    /// <summary>
    /// Neither the address a browser is sent to nor any line of the log holds the email, the account's id or the
    /// provider's id for the person, on each way the callback can go.
    /// </summary>
    [Test]
    public async Task TheAddressAndTheLog_HoldNothingOfThePerson()
    {
        const string email = "quiet@example.com", key = "quiet-key-7";
        using var theirs = _host.NewBrowser();
        await _host.SignUpAsync(theirs, email, Password);
        var me = await MeAsync(theirs);
        int before = _host.Log.LinesFrom(LogLevel.Trace).Count;

        // The test's own route would put the person in the address, so its answer is sent before the lines count.
        var said = new List<string>();
        foreach (var answer in new[]
                 {
                     ScriptedAnswer.Proving("google", key, email),
                     new ScriptedAnswer("google", key, email),
                     ScriptedAnswer.Proving("google", $"{key}-new", $"new-{email}"),
                     ScriptedAnswer.Proving("google", $"{key}-new", $"new-{email}")
                 })
        {
            using var browser = _host.NewBrowser();
            using var back = await ComeBackAsync(browser, answer);
            said.Add(back.Headers.Location!.ToString());
        }

        var lines = _host.Log.LinesFrom(LogLevel.Trace).Skip(before)
            .Where(line => !line.Contains("/test/external", StringComparison.Ordinal)).ToList();
        Assert.That(lines, Has.Some.Contains("/account/external/callback"), "the callback's own lines are kept");
        Assert.That(said.Concat(lines), Has.None.Contains("quiet").And.None.Contains(me!.UserId));
    }
}
