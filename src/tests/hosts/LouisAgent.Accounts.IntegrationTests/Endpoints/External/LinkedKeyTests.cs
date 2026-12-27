using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Accounts.IntegrationTests.ScriptedProvider;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.External;

/// <summary>
/// A signed-in person links a provider whose id for them the database can or can't keep: linked, or back on the
/// profile with a no and nothing kept. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class LinkedKeyTests
{
    private const string Database = "puls_accounts_test_linked_keys";
    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: app =>
        {
            ServerAnswers.Map(app);
            ScriptedProvider.Map(app);
        });
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>
    /// A key as long as its column is linked and one longer isn't, and after a no the account is as it was, and its
    /// person still signed in.
    /// </summary>
    [TestCase(128, "/profile", 1)]
    [TestCase(129, "/profile?failed=link", 0)]
    [TestCase(5000, "/profile?failed=link", 0)]
    public async Task AKey_IsLinkedWhenTheDatabaseCanKeepIt(int length, string landing, int kept)
    {
        using var theirs = _host.NewBrowser();
        await _host.SignUpAsync(theirs, $"key-{length}@example.com", "Long-enough-1");
        var me = await theirs.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web);
        string before = await StampAsync(me!.UserId);

        var answer = new ScriptedAnswer("google", new string('k', length), Xsrf: me.UserId);
        using var back = await ComeBackAsync(theirs, answer, link: true);

        var after = await theirs.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web);
        await using var db = Open(Database);
        int logins = await db.UserLogins.CountAsync(login => login.UserId == me.UserId);
        string stamp = await StampAsync(me.UserId);
        Assert.Multiple(() =>
        {
            Assert.That(back.Headers.Location?.ToString(), Is.EqualTo(landing));
            Assert.That(logins, Is.EqualTo(kept));
            Assert.That(after!.Logins, Has.Count.EqualTo(kept));
            Assert.That(stamp == before, Is.EqualTo(kept == 0), "the account's row changes only with a link");
        });
    }

    /// <summary>What Identity writes anew each time it saves the account.</summary>
    private static async Task<string> StampAsync(string userId)
    {
        await using var db = Open(Database);
        return (await db.Users.Where(user => user.Id == userId).Select(user => user.ConcurrencyStamp).SingleAsync())!;
    }
}
