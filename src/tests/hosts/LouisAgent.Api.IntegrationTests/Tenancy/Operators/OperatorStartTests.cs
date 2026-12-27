using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Testing.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static LouisAgent.Api.IntegrationTests.Tenancy.Operators.SecondSteps;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Operators;

/// <summary>
/// What a start does with the operators its settings name: it makes them members once, however many hosts start
/// together, and whoever is no longer named is no operator from then on. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class OperatorStartTests
{
    private const string Database = "louis_agent_test_operator_start";

    /// <summary>Each test starts from no database at all.</summary>
    [SetUp]
    public async Task StartFromNothing()
    {
        Needed();
        await DropAsync(Database);
    }

    /// <summary>Drops the database.</summary>
    [TearDown]
    public Task Drop() => DropAsync(Database);

    /// <summary>
    /// Whoever is taken off the list while signed in is refused once the host started again, second step and all,
    /// though they stay in the tenant; the reply about themselves says nothing of the operator then.
    /// </summary>
    [Test]
    public async Task TakenOffTheList_IsRefusedAfterTheNextStart()
    {
        string key, signIn, before;
        await using (var named = await StartAsync(Database, operators: ["olive"]))
        {
            await named.AddPersonAsync("olive", "operator");
            using var browser = named.OpenBrowser(WorkshopAddress);
            await browser.SignInAsync("olive");
            key = (await browser.TurnCodeOnAsync()).SharedKey;
            await browser.SignInAsync("olive", Totp.Now(key));
            before = await browser.AskAdminAsync();
            signIn = browser.SignIn!;
        }

        await using var host = await StartAsync(Database, operators: ["somebody-else"]);
        using var same = host.OpenBrowser(WorkshopAddress);
        same.SignIn = signIn;
        string after = await same.AskAdminAsync();
        string? said = OperatorIn(await same.ReadMeAsync());
        await same.SignInAsync("olive", Totp.Now(key));

        Assert.Multiple(async () =>
        {
            Assert.That((before, after, said), Is.EqualTo((LetIn, NotThere, (string?)null)));
            Assert.That(await same.AskAdminAsync(), Is.EqualTo(NotThere), "signed in again");
            Assert.That(await RowsAsync(host), Has.Count.EqualTo(1), "the row stays");
        });
    }

    /// <summary>
    /// Several hosts that start at the same moment make each membership once, and each of them comes up. The person is
    /// named twice, once in capitals, and is still one.
    /// </summary>
    [Test]
    public async Task HostsThatStartTogether_MakeEachMembershipOnce()
    {
        await using (var first = await StartAsync(Database))
        {
            await first.AddPersonAsync("olive");
            await first.AddPersonAsync("peter");
        }

        var hosts = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() => StartAsync(Database, operators: ["olive", " OLIVE ", "peter"]))));

        var rows = await RowsAsync(hosts[0]);
        foreach (var host in hosts) await host.DisposeAsync();
        Assert.That(rows, Is.EqualTo(new[] { ("olive", MembershipRole.Owner), ("peter", MembershipRole.Owner) }));
    }

    /// <summary>A person who is in the tenant already keeps what they are there: the start only adds.</summary>
    [Test]
    public async Task SomebodyInTheTenantAlready_StaysAsTheyAre()
    {
        await using (var first = await StartAsync(Database, operators: []))
            await first.AddPersonAsync("olive", "operator");

        await using var second = await StartAsync(Database, operators: ["olive"]);

        Assert.That(await RowsAsync(second), Is.EqualTo(new[] { ("olive", MembershipRole.Member) }));
    }

    /// <summary>A host whose settings name odd ids starts all the same, makes nobody, and tells of each.</summary>
    [Test]
    public async Task OddIds_DontStopTheStart()
    {
        var log = new KeptLog();
        string[] odd = [new('x', 5000), "'; DROP TABLE [Memberships]; --", "{Id}", "olive@example.com"];

        await using var host = await StartAsync(Database, operators: odd, log: log);

        var said = log.LinesFrom(LogLevel.Warning).Where(line => line.Contains("Accounts:Operators")).ToList();
        Assert.Multiple(async () =>
        {
            Assert.That(await RowsAsync(host), Is.Empty);
            Assert.That(said, Has.Count.EqualTo(odd.Length));
            Assert.That(said, Has.None.Contains("olive@example.com"), "an address typed there stays out of the log");
        });
    }

    /// <summary>Everybody in the operator's tenant, and what they are there.</summary>
    private static async Task<List<(string Person, MembershipRole Role)>> RowsAsync(TenancyHost host)
    {
        List<Membership> rows = [];
        await host.ChangeAsync(async db => rows = await db.Memberships.AsNoTracking()
            .Where(row => row.TenantId == "operator").OrderBy(row => row.AccountId).ToListAsync());
        return [.. rows.Select(row => (row.AccountId, row.Role))];
    }
}
