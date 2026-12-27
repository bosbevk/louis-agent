using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Store;

/// <summary>
/// The migrations build the accounts database on a real SQL Server, and its rules hold there: an email stands once in
/// the whole table, a membership joins an account and a tenant that exist, and a tenant isn't deleted from under
/// anybody. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set; a database of its own, dropped at the end.
/// </summary>
[Category("Integration")]
public class AccountsDatabaseTests
{
    /// <summary>A database only these tests use.</summary>
    private const string Database = "puls_accounts_test";

    /// <summary>Skips the fixture without a server, then builds the database from nothing with the migrations.</summary>
    [OneTimeSetUp]
    public async Task MigrateAnEmptyDatabase()
    {
        Needed();
        await ResetAsync(Database, new Tenant
        {
            Id = "home",
            Name = "Home"
        },
            new Tenant
            {
                Id = "acme",
                Name = "Acme",
                State = TenantState.Paused
            });
    }

    /// <summary>Cleans up after the tests by dropping their database.</summary>
    [OneTimeTearDown]
    public Task DropTheTestDatabase() => DropAsync(Database);

    /// <summary>One email is one account, whatever tenants the two would be in.</summary>
    [Test]
    public async Task TheSameEmail_IsRefusedTwice()
    {
        await using var context = Open(Database);
        var other = User("bob@example.com");
        other.UserName = "bob";
        other.NormalizedUserName = "BOB";
        context.Users.AddRange(User("bob@example.com"), other);

        Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>One person is in two tenants, each once, and leaves both when their account goes.</summary>
    [Test]
    public async Task APerson_IsInTwoTenants_AndLeavesThemWithTheirAccount()
    {
        await using var context = Open(Database);
        var ann = User("ann@example.com");
        context.Users.Add(ann);
        context.Memberships.AddRange(new Membership(ann.Id, "home") { Role = MembershipRole.Owner },
            new Membership(ann.Id, "acme"));
        await context.SaveChangesAsync();
        var kept = await context.Memberships.AsNoTracking().Where(m => m.AccountId == ann.Id)
            .OrderBy(m => m.TenantId).ToListAsync();

        await context.Users.Where(u => u.Id == ann.Id).ExecuteDeleteAsync();

        Assert.That(kept.Select(m => (m.TenantId, m.Role)), Is.EqualTo(new[]
            { ("acme", MembershipRole.Member), ("home", MembershipRole.Owner) }));
        Assert.That(await context.Memberships.AnyAsync(m => m.AccountId == ann.Id), Is.False);
    }

    /// <summary>A membership names a tenant that must exist.</summary>
    [Test]
    public async Task AMembership_InATenantThatDoesNotExist_IsRefused()
    {
        await using var context = Open(Database);
        var cat = User("cat@example.com");
        context.Users.Add(cat);
        context.Memberships.Add(new Membership(cat.Id, "nobody"));

        Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>A tenant with a product can't be deleted, and the product's row says from when and until when.</summary>
    [Test]
    public async Task ATenantsProduct_KeepsItsDates_AndItsTenant()
    {
        await using var context = Open(Database);
        context.TenantProducts.Add(new TenantProduct("home", "test", Now.ToOffset(TimeSpan.FromHours(2)))
        { Until = Now.AddDays(1) });
        await context.SaveChangesAsync();

        var kept = await context.TenantProducts.AsNoTracking().SingleAsync(p => p.TenantId == "home");
        Assert.That((kept.ProductId, kept.Since, kept.Until), Is.EqualTo(("test", Now, Now.AddDays(1))));
        Assert.That(() => context.Tenants.Where(t => t.Id == "home").ExecuteDeleteAsync(), Throws.Exception);
    }

    /// <summary>A tenant is kept as active or paused by name, and a name nobody knows is never read as active.</summary>
    [Test]
    public async Task ATenantsState_IsReadBack_OrRefused()
    {
        await using var context = Open(Database);
        var states = await context.Tenants.Where(t => t.Id == "home" || t.Id == "acme").OrderBy(t => t.Id)
            .Select(t => t.State).ToListAsync();
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO Tenants (Id, Name, State) VALUES ('odd', 'Odd', ''), ('odder', 'Odder', 'gone')");

        Assert.That(states, Is.EqualTo(new[] { TenantState.Paused, TenantState.Active }));
        foreach (string id in new[] { "odd", "odder" })
            Assert.That(() => context.Tenants.AsNoTracking().SingleAsync(t => t.Id == id),
                Throws.InvalidOperationException.With.Message.Contains("names no TenantState"));
    }
}
