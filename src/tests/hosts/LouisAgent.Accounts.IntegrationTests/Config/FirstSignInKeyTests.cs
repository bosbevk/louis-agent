using System.Reflection;
using System.Security.Claims;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Store.Locks;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.KeyManagement.Internal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Config;

/// <summary>
/// Copies of a host that start at the same moment and find no sign-in key to use make one between them, so each takes
/// the other's sign-ins from its start. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class FirstSignInKeyTests
{
    private const string Database = "louis_agent_test_first_key";

    /// <summary>A database the tests about one that isn't there yet, or stays empty, have for themselves.</summary>
    private const string NewDatabase = "louis_agent_test_first_key_new";

    /// <summary>Enough pairs that two keys are never missed by luck.</summary>
    private const int Rounds = 10;

    /// <summary>Long enough for a slow machine, short enough to fail a hang.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private DirectoryInfo _parent = null!;

    /// <summary>What the folder holds before the copies start.</summary>
    public enum KeyBefore
    {
        /// <summary>Nothing.</summary>
        None,

        /// <summary>A key whose time is over, as when every copy was off for months.</summary>
        Expired,

        /// <summary>A key somebody took back.</summary>
        Revoked
    }

    /// <summary>A database that is up to date, so the copies meet at the key and not at an upgrade.</summary>
    [OneTimeSetUp]
    public Task StartFromNothing()
    {
        Needed();
        return ResetAsync(Database);
    }

    /// <summary>Drops the databases.</summary>
    [OneTimeTearDown]
    public async Task Drop()
    {
        await DropAsync(Database);
        await DropAsync(NewDatabase);
    }

    [SetUp]
    public void MakeTheParent() => _parent = Directory.CreateTempSubdirectory("first-sign-in-key-test-");

    [TearDown]
    public void RemoveTheParent() => _parent?.Delete(recursive: true);

    /// <summary>
    /// Two copies started together make one key, and each reads the cookie the other sealed with the keys it has from
    /// its start: the two minutes in which ASP.NET Core still looks for a key it doesn't know are ended first.
    /// </summary>
    [Test]
    public async Task TwoCopiesStartedTogether_MakeOneKey_AndReadEachOthersCookies([Values] KeyBefore before)
    {
        var rounds = new List<(int KeysMade, bool SecondReads, bool FirstReads)>();
        for (int round = 0; round < Rounds; round++)
        {
            string keys = Path.Combine(_parent.FullName, $"{round}");
            await PutAsync(before, keys);
            int already = CountKeys(keys);
            await using var first = Build(Database, keys);
            await using var second = Build(Database, keys);

            await StartTogetherAsync(first, second);

            rounds.Add((CountKeys(keys) - already, Reads(second, SealIn(first)), Reads(first, SealIn(second))));
        }

        Assert.That(rounds, Is.All.EqualTo((1, true, true)));
    }

    /// <summary>
    /// The very first start of a product, with no database yet, which only one copy can make. Whichever stops over it
    /// is told so by the database, leaves no key behind, and starts on the other's when it is started again.
    /// </summary>
    [Test]
    public async Task WithNoDatabaseYet_OneKeyIsMade()
    {
        await DropAsync(NewDatabase);
        string keys = Path.Combine(_parent.FullName, "keys");
        await using var first = Build(NewDatabase, keys);
        await using var second = Build(NewDatabase, keys);

        var starts = StartTogetherAsync(first, second);
        await starts.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await using var again = Build(NewDatabase, keys);
        again.UseLouisAgentAccounts(ChildAccount.Host);

        Assert.Multiple(() =>
        {
            Assert.That(starts.Exception?.InnerExceptions ?? [], Is.All.InstanceOf<SqlException>());
            Assert.That(CountKeys(keys), Is.EqualTo(1));
        });
    }

    /// <summary>A copy whose connection is cut while it has its turn keeps nobody out: the next goes on and starts.</summary>
    [Test]
    public async Task ACopyThatDiesInItsTurn_LetsTheNextGoOn()
    {
        string keys = Path.Combine(_parent.FullName, "keys");
        await using var next = Build(Database, keys);
        await using var dying = await HeldTurn.TakeAsync(Build(Database, Path.Combine(_parent.FullName, "others")));

        var start = Task.Run(() => next.UseLouisAgentAccounts(ChildAccount.Host));
        bool waited = await IsWaitedForAsync();
        int keysWhileWaiting = CountKeys(keys);
        await CutTheHolderOffAsync();
        await start.WaitAsync(Timeout);

        Assert.That((waited, keysWhileWaiting, CountKeys(keys)), Is.EqualTo((true, 0, 1)));
    }

    /// <summary>
    /// Waiting has an end: the start stops with what to do, the log says why, and no second key is made.
    /// </summary>
    [Test]
    public async Task ATurnThatDoesntCome_StopsTheStart_SayingWhatToDo()
    {
        string keys = Path.Combine(_parent.FullName, "keys");
        var log = new KeptLog();
        await using var late = Build(Database, keys, log);
        await using var held = await HeldTurn.TakeAsync(Build(Database, Path.Combine(_parent.FullName, "others")));

        Assert.That(() => SignInKeys.Prepare(late, ChildAccount.Host, SignInKeysGuard.AskTheRunner,
                work => FirstKeyLock.Hold(late, work, TimeSpan.FromSeconds(1))),
            Throws.InvalidOperationException.With.Message.Contains("waited 00:00:01").And.Message
                .Contains("Start it again").And.Message.Contains("Accounts:SignInKeysDirectory"));

        Assert.Multiple(() =>
        {
            Assert.That(log.LinesFrom(LogLevel.Critical), Has.One.Contains("LouisAgent.FirstSignInKey"));
            Assert.That(CountKeys(keys), Is.Zero);
        });
    }

    /// <summary>A folder that can't be used stops the start before the database is upgraded, which has no way back.</summary>
    [Test]
    public async Task AKeyThatCantBeRead_StopsTheStart_BeforeTheUpgrade()
    {
        await DropAsync(NewDatabase);
        string keys = _parent.CreateSubdirectory("keys").FullName;
        await File.WriteAllTextAsync(Path.Combine(keys, $"key-{Guid.NewGuid()}.xml"), "not a key");
        await using var app = Build(NewDatabase, keys);

        Assert.That(() => app.UseLouisAgentAccounts(ChildAccount.Host),
            Throws.InvalidOperationException.With.Message.Contains(keys));

        await using var db = Open(NewDatabase);
        Assert.That(await db.Database.GetAppliedMigrationsAsync(), Is.Empty);
    }

    /// <summary>Starts both at the same moment: neither goes on until the other is there too.</summary>
    private static Task StartTogetherAsync(params WebApplication[] copies)
    {
        var together = new Barrier(copies.Length);
        return Task.WhenAll(copies.Select(copy => Task.Run(() =>
        {
            together.SignalAndWait(Timeout);
            copy.UseLouisAgentAccounts(ChildAccount.Host);
        })));
    }

    /// <summary>Puts what the folder holds before the copies start.</summary>
    private static async Task PutAsync(KeyBefore before, string folder)
    {
        if (before is KeyBefore.None) return;

        await using var app = Build(Database, folder);
        var keys = app.Services.GetRequiredService<IKeyManager>();
        var now = DateTimeOffset.UtcNow;
        if (before is KeyBefore.Expired) keys.CreateNewKey(now.AddDays(-100), now.AddDays(-10));
        else keys.RevokeKey(keys.CreateNewKey(now.AddDays(-1), now.AddDays(89)).KeyId);
    }

    /// <summary>The key files in the folder; none while there is no folder.</summary>
    private static int CountKeys(string folder) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, "key-*.xml").Length : 0;

    /// <summary>The sign-in cookie of somebody who signed in at this copy.</summary>
    private static string SealIn(WebApplication app)
    {
        var sam = new ClaimsIdentity([new Claim(ClaimTypes.Name, "sam")], IdentityConstants.ApplicationScheme);
        return CookiesOf(app).Protect(new AuthenticationTicket(new ClaimsPrincipal(sam),
            IdentityConstants.ApplicationScheme));
    }

    /// <summary>
    /// Whether this copy reads the cookie with the keys it has. ASP.NET Core reads its folder again for a key it
    /// doesn't know, but only in the two minutes after a start, so their end is moved into the past.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/aspnetcore/blob/v11.0.1/src/DataProtection/DataProtection/src/KeyManagement/KeyRingProvider.cs">KeyRingProvider: AutoRefreshWindowEnd</seealso>
    private static bool Reads(WebApplication app, string cookie)
    {
        var ring = app.Services.GetRequiredService<IKeyRingProvider>();
        ring.GetType().GetProperty("AutoRefreshWindowEnd", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(ring, DateTime.UtcNow.AddMinutes(-1));
        return CookiesOf(app).Unprotect(cookie)?.Principal.Identity?.Name == "sam";
    }

    /// <summary>What seals and reads this copy's sign-in cookie.</summary>
    private static ISecureDataFormat<AuthenticationTicket> CookiesOf(WebApplication app) =>
        app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme).TicketDataFormat;

    /// <summary>Whether a copy comes to stand waiting for its turn.</summary>
    private static async Task<bool> IsWaitedForAsync()
    {
        for (var until = DateTime.UtcNow + TimeSpan.FromSeconds(20); DateTime.UtcNow < until;)
        {
            if ((await FindSessionsAsync("WAIT")).Count > 0) return true;
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }

        return false;
    }

    /// <summary>Ends the connection of whoever has the turn, as the server does when a program dies.</summary>
    private static async Task CutTheHolderOffAsync()
    {
        await using var db = Open(Database);
        foreach (int session in await FindSessionsAsync("GRANT"))
            await db.Database.ExecuteSqlAsync($"DECLARE @cut nvarchar(20) = CONCAT('KILL ', {session}); EXEC (@cut)");
    }

    /// <summary>The connections that have an application's lock on the database, or wait for one.</summary>
    private static async Task<List<int>> FindSessionsAsync(string status)
    {
        await using var db = Open(Database);
        return await db.Database.SqlQuery<int>($"""
                                                SELECT CAST(request_session_id AS int) AS Value FROM sys.dm_tran_locks
                                                WHERE resource_type = 'APPLICATION' AND request_status = {status}
                                                  AND resource_database_id = DB_ID()
                                                """).ToListAsync();
    }

    /// <summary>A copy of a program with accounts on and one product, not started yet.</summary>
    private static WebApplication Build(string database, string keys, KeptLog? log = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        if (log is not null) builder.Logging.AddProvider(log);
        builder.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Products:test:Hosts:0", "localhost")
        ]);
        var address = new SqlConnectionStringBuilder(Url) { InitialCatalog = database };
        builder.AddLouisAgentAccounts(new AccountsOptions
        {
            SqlUrl = address.ConnectionString,
            SignInKeysDirectory = keys
        });
        return builder.Build();
    }

    /// <summary>A copy that has the turn and does nothing with it until the test is over.</summary>
    private sealed class HeldTurn : IAsyncDisposable
    {
        private readonly WebApplication _copy;
        private readonly TaskCompletionSource _over = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Task _turn;

        private HeldTurn(WebApplication copy)
        {
            _copy = copy;
            _turn = Task.Run(() => FirstKeyLock.Hold(copy, () =>
            {
                _taken.SetResult();
                _over.Task.Wait(Timeout);
            }));
        }

        /// <summary>Takes the turn as this copy, and comes back once it has it.</summary>
        public static async Task<HeldTurn> TakeAsync(WebApplication copy)
        {
            var turn = new HeldTurn(copy);
            await turn._taken.Task.WaitAsync(Timeout);
            return turn;
        }

        /// <summary>Gives the turn back; one that was cut off may have nothing to give back.</summary>
        public async ValueTask DisposeAsync()
        {
            _over.SetResult();
            await _turn.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await _copy.DisposeAsync();
        }
    }
}
