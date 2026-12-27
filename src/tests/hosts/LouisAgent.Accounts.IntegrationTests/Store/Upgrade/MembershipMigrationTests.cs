using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using LouisAgent.Accounts.IntegrationTests.Store.Upgrade.Earlier;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade;

/// <summary>
/// From one tenant on every account to a membership for each: a database the earlier version made and used keeps all
/// its accounts, or stays just as it was, and nothing is upgraded before a person says a copy was taken. And which
/// tenants the start makes, and who joins them. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class MembershipMigrationTests
{
    private const string Database = "puls_accounts_test_upgrade";

    /// <summary>The upgrade itself, by the name a person gives once the copy is taken.</summary>
    private const string Upgrade = "20261227144726_OneAccountManyTenants";

    private const string Password = "Long-enough-1";
    private const string Origin = "http://localhost";
    private const string AuthenticatorKey = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP";

    /// <summary>In one tenant, with a password and a login at Google.</summary>
    private static readonly EarlierPerson Ben = new("acme", "ben@example.com", Password)
    { GoogleKey = "ben-at-google" };

    /// <summary>In another, with a second step beside those.</summary>
    private static readonly EarlierPerson Ann = new("home", "ann@example.com", Password)
    {
        GoogleKey = "ann-at-google",
        AuthenticatorKey = AuthenticatorKey
    };

    [SetUp]
    public async Task StartWithNoDatabase()
    {
        Needed();
        await DropAsync(Database);
    }

    [TearDown]
    public Task DropTheTestDatabase() => DropAsync(Database);

    /// <summary>
    /// Every account is there with its id and all that opens it, in the tenant it was in and in no other, and each
    /// way in still works: the password, the code after it, the passkey, and the linked login.
    /// </summary>
    [Test]
    public async Task EveryAccount_KeepsItsIdAndGetsOneMembership()
    {
        using var phone = new SoftwareAuthenticator();
        string ann, ben;
        await using (var earlier = await EarlierVersion.StartAsync(Database))
        {
            ann = await earlier.AddAsync(Ann with { Passkey = phone.Kept("localhost", Now) });
            ben = await earlier.AddAsync(Ben);
        }

        // The one column that goes is left out of both, so nothing else on an account may differ.
        var before = await DatabaseContents.ReadAsync(Database, except: "TenantId");
        await using var host = await StartAsync(map: ScriptedProvider.Map);
        var after = await DatabaseContents.ReadAsync(Database, except: "TenantId");

        string handle = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(ann));
        var memberships = await MembershipsAsync();
        string[] accountTables = [.. before.Rows.Keys.Where(table => table.StartsWith("AspNet"))];
        Assert.Multiple(() =>
        {
            Assert.That(memberships, Is.EquivalentTo(new[]
                { (ann, "home", MembershipRole.Member), (ben, "acme", MembershipRole.Member) }));
            Assert.That(before.Rows["AspNetUserPasskeys"], Has.Count.EqualTo(1), "there was something to keep");
            foreach (string table in accountTables)
                Assert.That(after.Rows[table], Is.EqualTo(before.Rows[table]), table);
        });

        var signedIn = new[]
        {
            await PasswordAsync(host, new LoginBody(Ben.Email, Password)),
            await GoogleAsync(host, Ben),
            await PasswordAsync(host, new LoginBody(Ann.Email, Password)),
            await PasswordAsync(host, new LoginBody(Ann.Email, Password, Totp.Now(AuthenticatorKey))),
            await GoogleAsync(host, Ann),
            await PasskeyAsync(host, phone, handle)
        };
        // Ben is still in Acme, which nobody gave this product yet, so here he is in no tenant.
        Assert.That(signedIn, Is.EqualTo(new[]
        {
            (ben, null), (ben, null),
            ("nobody", null), (ann, "home"), (ann, "home"), (ann, "home")
        }), "Ben's password and Google; Ann's password alone, with the code, Google with the code, and the passkey");
    }

    /// <summary>
    /// With accounts in it, and nobody's word that a copy was taken, the database stays as it is, and the refusal says
    /// what to do. Then the same host starts.
    /// </summary>
    [Test]
    public async Task AccountsAndNoWord_StopsTheStart_AndChangesNothing()
    {
        await AssertWordNeededAsync(given: null);

        await using var host = await StartAsync();
        Assert.That(await MembershipsAsync(), Has.Count.EqualTo(2));
    }

    /// <summary>The word names this one upgrade: an earlier one's name, or anything else, says nothing of it.</summary>
    [TestCase("20261107111433_Accounts")]
    [TestCase("OneAccountManyTenants")]
    [TestCase("yes")]
    public Task TheNameOfAnEarlierUpgrade_IsNotEnough(string given) => AssertWordNeededAsync(given);

    /// <summary>
    /// With no account in it there is nothing to lose: a database that isn't there yet, and one the earlier version
    /// made, are brought up to date by themselves. Nor does a start with nothing to upgrade ask, whoever joined since.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ANewDatabase_NeedsNoWord(bool madeEarlier)
    {
        if (madeEarlier) await (await EarlierVersion.StartAsync(Database)).DisposeAsync();

        Assert.That(async () =>
        {
            await using var host = await AccountsTestHost.StartAsync(Database);
            await host.SignUpAsync(Ann.Email, Password);
        }, Throws.Nothing);
        Assert.That(async () => await (await AccountsTestHost.StartAsync(Database)).DisposeAsync(), Throws.Nothing);
    }

    /// <summary>Two accounts with one email, in whatever case, are counted before anything is changed.</summary>
    [Test]
    public async Task TwoWithOneEmail_ChangesNothing() =>
        await AssertRefusedAsync(Ben with { Email = "ANN@example.com", UserName = "ben", GoogleKey = null });

    /// <summary>And so are two with one user name, each with an email of their own.</summary>
    [Test]
    public async Task TwoWithOneUserName_ChangesNothing() =>
        await AssertRefusedAsync(Ben with { UserName = "Ann@example.com", GoogleKey = null });

    /// <summary>
    /// With a double the host doesn't start, and the earlier version goes on: people sign in and register there. Once
    /// a person settled it, the same host starts.
    /// </summary>
    [Test]
    public async Task ADouble_LeavesTheHostUnstarted_AndTheOldVersionRuns()
    {
        string ben;
        await using (var before = await EarlierVersion.StartAsync(Database))
        {
            await before.AddAsync(Ann with { AuthenticatorKey = null });
            ben = await before.AddAsync(Ben with { Email = Ann.Email, UserName = Ann.Email });
        }

        Assert.That(() => StartAsync(),
            Throws.InvalidOperationException.With.Message.StartsWith("2 accounts share an email or a user name"));

        await using (var earlier = await EarlierVersion.StartAsync(Database))
        {
            Assert.That(await earlier.SignInAsync(Ann.Email, Password), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await earlier.RegisterAsync("cas@example.com", Password), Is.EqualTo(HttpStatusCode.OK));
            await earlier.ChangeEmailAsync(ben, Ben.Email);
        }

        await using var host = await StartAsync();
        Assert.That((await PasswordAsync(host, new LoginBody(Ben.Email, Password))).UserId, Is.EqualTo(ben));
        Assert.That(await MembershipsAsync(), Has.Count.EqualTo(3).And.Member((ben, "acme", MembershipRole.Member)));
    }

    /// <summary>
    /// A double made while the host stands at the lock is counted too, so it is told by its ids and not by the
    /// database, whose own refusal would hold the email.
    /// </summary>
    [Test]
    public async Task ADoubleMadeWhileItWaits_ChangesNothing()
    {
        await using var earlier = await EarlierVersion.StartAsync(Database);
        string ann = await earlier.AddAsync(Ann);
        var log = new KeptLog();

        var (starting, before, ben) = await AddWhileItWaitsAsync(earlier, Ben with { Email = Ann.Email },
            () => StartAsync(log));

        await AssertDoubledAsync(starting, log, before, ann, ben);
    }

    /// <summary>
    /// The first account of all, made while a host with nobody's word stands at the lock: it is counted there again,
    /// and the refusal is the same one.
    /// </summary>
    [Test]
    public async Task AnAccountMadeWhileItWaits_NeedsTheWordToo()
    {
        await using var earlier = await EarlierVersion.StartAsync(Database);
        var log = new KeptLog();

        var (starting, before, _) = await AddWhileItWaitsAsync(earlier, Ann,
            () => AccountsTestHost.StartAsync(Database, log: log));

        await AssertStoppedAsync(starting, log, before, CopyNeeded(accounts: 1));
    }

    /// <summary>
    /// Somebody who registers with the earlier version just after the count, or takes another's email there, waits for
    /// the upgrade to end, so what was counted is what is moved.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task NobodyIsAddedOrChanged_BetweenTheCountAndTheEnd(bool registers)
    {
        await using var earlier = await EarlierVersion.StartAsync(Database);
        string ann = await earlier.AddAsync(Ann);
        string cas = await earlier.AddAsync(new EarlierPerson("acme", "cas@example.com", Password));
        var another = new AfterTheCountInterceptor(Database, () => registers
            ? earlier.AddAsync(Ben with { Email = Ann.Email })
            : earlier.ChangeEmailAsync(cas, Ann.Email));

        await using var db = Open(Database, another);
        await AccountsMigrator.MigrateAsync(db, Upgrade, new KeptLog());

        Assert.That(another.Meanwhile, Is.Not.Null, "there was a count");
        Assert.That(() => another.Meanwhile!, Throws.Exception, "the earlier version met the new tables");
        Assert.That(await MembershipsAsync(), Is.EquivalentTo(new[]
            { (ann, "home", MembershipRole.Member), (cas, "acme", MembershipRole.Member) }));
    }

    /// <summary>
    /// Whichever command is the last one sent, the database is the old one, whole, until the upgrade is whole; and
    /// the next start carries on from there as if nothing had been tried.
    /// </summary>
    [Test]
    public async Task CutOffHalfWay_LeavesTheOldDatabase_AndRunsAgain()
    {
        string ben;
        await using (var earlier = await EarlierVersion.StartAsync(Database))
        {
            await earlier.AddAsync(Ann);
            ben = await earlier.AddAsync(Ben);
        }

        // Each cut is one command further, on the database the cut before it left.
        var old = await DatabaseContents.ReadAsync(Database);
        var cutAfter = new List<string>();
        DatabaseContents now;
        while (true)
        {
            string? last = await StartCutOffAsync(after: cutAfter.Count + 1);
            now = await DatabaseContents.ReadAsync(Database);
            if (last is null || !now.IsSameAs(old)) break;
            cutAfter.Add(last);
        }

        await using var host = await StartAsync();
        Assert.Multiple(async () =>
        {
            Assert.That(cutAfter, Has.Some.Contains("INTO [Memberships]"), "it was cut off with the people half moved");
            Assert.That(cutAfter, Has.Some.Contains("DROP COLUMN [TenantId]"), "and with their tenant gone");
            Assert.That(cutAfter, Has.Some.Contains("INTO [__EFMigrationsHistory]"), "and after its last command");
            Assert.That(now.Rows["Memberships"], Has.Count.EqualTo(2), "and what follows the old one is the whole new");
            Assert.That(now.Rows["__EFMigrationsHistory"], Has.Count.EqualTo(2));
            Assert.That((await PasswordAsync(host, new LoginBody(Ben.Email, Password))).UserId, Is.EqualTo(ben));
            Assert.That(await MembershipsAsync(), Has.Member((ben, "acme", MembershipRole.Member)));
        });
    }

    /// <summary>
    /// Two copies of the host that reach the upgrade together do it once: the second waits, finds it done, and runs.
    /// </summary>
    [Test]
    public async Task TwoCopiesAtOnce_MigrateOnce()
    {
        string ben;
        await using (var earlier = await EarlierVersion.StartAsync(Database))
        {
            await earlier.AddAsync(Ann);
            ben = await earlier.AddAsync(Ben);
        }

        var held = await HeldMigrationLock.TakeAsync(Database);
        var starting = Enumerable.Range(0, 2).Select(_ => Task.Run(() => StartAsync())).ToList();
        await held.WaitForHostsAsync(2);
        await held.DisposeAsync();
        await using var first = await starting[0];
        await using var second = await starting[1];

        var now = await DatabaseContents.ReadAsync(Database);
        Assert.Multiple(async () =>
        {
            Assert.That(await MembershipsAsync(),
                Has.Count.EqualTo(2).And.Member((ben, "acme", MembershipRole.Member)));
            Assert.That(now.Rows["__EFMigrationsHistory"], Has.Count.EqualTo(2), "the first migration, and this one");
            foreach (var host in new[] { first, second })
                Assert.That((await PasswordAsync(host, new LoginBody(Ben.Email, Password))).UserId, Is.EqualTo(ben));
        });
    }

    /// <summary>
    /// Two copies that both come to a table's missing row at the same moment make it once, and both start.
    /// </summary>
    [TestCase("Tenants")]
    [TestCase("TenantProducts")]
    public async Task TwoCopiesSeedTheOpenTenantOnce(string table)
    {
        await ResetAsync(Database);
        var held = await HeldTable.TakeAsync(Database, table);
        var starting = Enumerable.Range(0, 2).Select(_ => Task.Run(() => AccountsTestHost.StartAsync(Database)))
            .ToList();
        await held.WaitForHostsAsync(2);
        await held.DisposeAsync();

        Assert.That(async () =>
        {
            foreach (var host in await Task.WhenAll(starting)) await host.DisposeAsync();
        }, Throws.Nothing);
        var now = await DatabaseContents.ReadAsync(Database);
        Assert.That((now.Rows["Tenants"].Count, now.Rows["TenantProducts"].Count), Is.EqualTo((1, 1)));
    }

    /// <summary>A product somebody took away stays away at the next start, and a tenant keeps its name.</summary>
    [Test]
    public async Task AProductTakenAway_IsNotGivenBackAtTheStart()
    {
        await (await AccountsTestHost.StartAsync(Database)).DisposeAsync();
        await using (var db = Open(Database))
        {
            (await db.TenantProducts.SingleAsync()).Until = Now;
            var home = await db.Tenants.SingleAsync();
            (home.Name, home.State) = ("The Smiths", TenantState.Paused);
            await db.SaveChangesAsync();
        }

        var before = await DatabaseContents.ReadAsync(Database);
        await (await AccountsTestHost.StartAsync(Database)).DisposeAsync();
        var after = await DatabaseContents.ReadAsync(Database);

        Assert.That(after.Rows["TenantProducts"], Is.EqualTo(before.Rows["TenantProducts"]));
        Assert.That(after.Rows["Tenants"], Is.EqualTo(before.Rows["Tenants"]));
    }

    /// <summary>
    /// A new account joins the open tenant as a member, by registering or through a provider; and when it can't join,
    /// there is no account either.
    /// </summary>
    [Test]
    public async Task ANewAccount_JoinsTheOpenTenant()
    {
        await using var host = await AccountsTestHost.StartAsync(Database, map: ScriptedProvider.Map);
        await host.SignUpAsync(Ann.Email, Password);
        using var browser = host.NewBrowser();
        using var made = await ScriptedProvider.ComeBackAsync(browser,
            ScriptedAnswer.Proving("google", Ben.GoogleKey!, Ben.Email));

        var tenants = (await MembershipsAsync()).Select(m => (m.TenantId, m.Role));
        Assert.That(tenants, Is.EqualTo(Enumerable.Repeat(("home", MembershipRole.Member), 2)));

        // The tenant's row goes, so the membership can't be kept and neither may the account.
        await using (var db = Open(Database))
        {
            await db.Users.ExecuteDeleteAsync();
            await db.TenantProducts.ExecuteDeleteAsync();
            await db.Tenants.ExecuteDeleteAsync();
        }

        using var stranger = host.NewBrowser();
        var account = new RegisterBody("cas@example.com", Password);
        Assert.That(() => stranger.PostAsJsonAsync("/account/register", account, AccountJson.Web),
            Throws.InstanceOf<DbUpdateException>());
        await using var after = Open(Database);
        Assert.That(await after.Users.CountAsync(), Is.Zero, "an account without its membership was kept");
    }

    /// <summary>With Ann and this double of hers, a start is refused and nothing in the database differs.</summary>
    private static async Task AssertRefusedAsync(EarlierPerson twin)
    {
        string ann, other;
        await using (var earlier = await EarlierVersion.StartAsync(Database))
        {
            ann = await earlier.AddAsync(Ann);
            other = await earlier.AddAsync(twin);
            await earlier.AddAsync(new EarlierPerson("home", "cas@example.com", Password));
        }

        var before = await DatabaseContents.ReadAsync(Database);
        var log = new KeptLog();
        await AssertDoubledAsync(StartAsync(log), log, before, ann, other);
    }

    /// <summary>The start was refused because of these two accounts, which the log names too, by their ids.</summary>
    private static async Task AssertDoubledAsync(Task<AccountsTestHost> starting, KeptLog log, DatabaseContents before,
        string one, string other)
    {
        string[] told = ["2 accounts share an email or a user name", one, other];
        await AssertStoppedAsync(starting, log, before, told);
        Assert.Multiple(() =>
        {
            foreach (string part in told) Assert.That(log.LinesFrom(LogLevel.Trace), Has.Some.Contains(part));
        });
    }

    /// <summary>
    /// With two accounts of the earlier version and only this for a word, a start is refused: it says how many
    /// accounts there are, that a copy is the way back, and the setting with the exact name to give it.
    /// </summary>
    private static async Task AssertWordNeededAsync(string? given)
    {
        await using (var earlier = await EarlierVersion.StartAsync(Database))
        {
            await earlier.AddAsync(Ann);
            await earlier.AddAsync(Ben);
        }

        var before = await DatabaseContents.ReadAsync(Database);
        var log = new KeptLog();
        await AssertStoppedAsync(AccountsTestHost.StartAsync(Database, log: log, copyTakenBefore: given), log, before,
            CopyNeeded(accounts: 2));
    }

    /// <summary>What the refusal says when the word is missing and there are this many accounts.</summary>
    private static string[] CopyNeeded(int accounts) =>
    [
        $"holds {accounts} account(s)", "no way back but a copy", $"set Accounts:CopyTakenBefore to {Upgrade} and"
    ];

    /// <summary>
    /// Starts a host, and once it stands at the migrations' lock adds this person with the earlier version. Gives the
    /// start as it goes on, the database as it was just before, and the person's id.
    /// </summary>
    private static async Task<(Task<AccountsTestHost> Starting, DatabaseContents Before, string Id)>
        AddWhileItWaitsAsync(EarlierVersion earlier, EarlierPerson person, Func<Task<AccountsTestHost>> start)
    {
        await using var held = await HeldMigrationLock.TakeAsync(Database);
        var starting = Task.Run(start);
        await held.WaitForHostsAsync(1);
        string id = await earlier.AddAsync(person);
        return (starting, await DatabaseContents.ReadAsync(Database), id);
    }

    /// <summary>
    /// The start was refused and said all of this, neither it nor the log holds an email, and the database is as it
    /// was.
    /// </summary>
    private static async Task AssertStoppedAsync(Task<AccountsTestHost> starting, KeptLog log, DatabaseContents before,
        params string[] told)
    {
        var refused = await starting.ContinueWith(start => start.Exception?.InnerException);
        var now = await DatabaseContents.ReadAsync(Database);

        Assert.Multiple(() =>
        {
            foreach (string part in told) Assert.That(refused?.Message ?? "it started", Does.Contain(part));
            Assert.That(log.LinesFrom(LogLevel.Trace).Append($"{refused}"),
                Has.None.Contains("example.com").IgnoreCase);
            Assert.That(now.Schema, Is.EqualTo(before.Schema));
            Assert.That(now.Rows, Is.EqualTo(before.Rows));
        });
    }

    /// <summary>Starts the host with a person's word that the copy was taken.</summary>
    private static Task<AccountsTestHost> StartAsync(KeptLog? log = null, Action<WebApplication>? map = null) =>
        AccountsTestHost.StartAsync(Database, map: map, log: log, copyTakenBefore: Upgrade);

    /// <summary>Cuts the upgrade off after this many commands: the last one, or none if it got through.</summary>
    private static async Task<string?> StartCutOffAsync(int after)
    {
        var cut = new CutOffInterceptor(after);
        await using var db = Open(Database, cut);
        try
        {
            await AccountsMigrator.MigrateAsync(db, Upgrade, new KeptLog());
        }
        catch (CutOffException)
        {
            // The start died there, as it was told to.
        }

        return cut.LastCommand;
    }

    /// <summary>Who is in which tenant now, and as what.</summary>
    private static async Task<List<(string AccountId, string TenantId, MembershipRole Role)>> MembershipsAsync()
    {
        await using var db = Open(Database);
        var rows = await db.Memberships.ToListAsync();
        return [.. rows.Select(m => (m.AccountId, m.TenantId, m.Role))];
    }

    /// <summary>Who a new browser is signed in as after this password, and the code when one is sent.</summary>
    private static async Task<(string UserId, string? TenantId)> PasswordAsync(AccountsTestHost host, LoginBody login)
    {
        using var browser = host.NewBrowser();
        using var answer = await browser.PostAsJsonAsync("/account/login?useCookies=true", login, AccountJson.Web);
        return await MeAsync(browser);
    }

    /// <summary>The same after a sign-in at Google, with the code when the account asks for one.</summary>
    private static async Task<(string UserId, string? TenantId)> GoogleAsync(AccountsTestHost host,
        EarlierPerson person)
    {
        using var browser = host.NewBrowser();
        using var back = await ScriptedProvider.ComeBackAsync(browser, new ScriptedAnswer("google", person.GoogleKey));
        if (person.AuthenticatorKey is null) return await MeAsync(browser);

        var code = new ExternalCodeBody(Totp.Now(person.AuthenticatorKey));
        using var answer = await browser.PostAsJsonAsync("/account/external/code", code, AccountJson.Web);
        return await MeAsync(browser);
    }

    /// <summary>The same after a sign-in with the passkey on this phone.</summary>
    private static async Task<(string UserId, string? TenantId)> PasskeyAsync(AccountsTestHost host,
        SoftwareAuthenticator phone, string handle)
    {
        using var browser = host.NewBrowser();
        browser.DefaultRequestHeaders.Add("Origin", Origin);
        using var options = await browser.PostAsync("/account/passkeys/request-options", null);
        var login = new PasskeyLoginBody(phone.Get(await options.Content.ReadAsStringAsync(), Origin, handle));
        using var answer = await browser.PostAsJsonAsync("/account/passkeys/login", login, AccountJson.Web);
        return await MeAsync(browser);
    }

    /// <summary>Who this browser is signed in as, and in which tenant.</summary>
    private static async Task<(string UserId, string? TenantId)> MeAsync(HttpClient browser)
    {
        using var me = await browser.GetAsync("/account/me");
        if (me.StatusCode != HttpStatusCode.OK) return ("nobody", null);
        var info = await me.Content.ReadFromJsonAsync<AccountInfo>(AccountJson.Web);
        return (info!.UserId, info.TenantId);
    }
}
