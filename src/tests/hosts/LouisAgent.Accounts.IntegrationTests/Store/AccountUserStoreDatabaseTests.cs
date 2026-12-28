using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Store;

/// <summary>
/// The store finds a person whatever their tenants, and a new account joins the open tenant of the product it was made
/// at, the way Identity's register route makes one. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class AccountUserStoreDatabaseTests
{
    private const string Database = "puls_accounts_test_store";

    [OneTimeSetUp]
    public async Task BuildTheDatabase()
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
                Name = "Acme"
            });

        // Ann has one account, and it is in both tenants.
        await using var db = Open(Database);
        var ann = User("ann@example.com");
        db.Users.Add(ann);
        db.Memberships.AddRange(new Membership(ann.Id, "home"), new Membership(ann.Id, "acme"));
        await db.SaveChangesAsync();
    }

    [OneTimeTearDown]
    public Task DropTheTestDatabase() => DropAsync(Database);

    /// <summary>A store for a request that reached a product with this open tenant.</summary>
    private static AccountUserStore StoreAt(AccountsDbContext db, string? openTenant)
    {
        var product = new CurrentProduct();
        product.Set("test", new ProductOptions { OpenTenant = openTenant });
        return new AccountUserStore(db, product, new FakeTimeProvider(Now));
    }

    /// <summary>A product whose open tenant Ann isn't in finds her all the same.</summary>
    [Test]
    public async Task FindByEmailAndByName_FindThePerson_WhateverTheirTenants()
    {
        await using var db = Open(Database);
        using var store = StoreAt(db, openTenant: "other");

        var byEmail = await store.FindByEmailAsync("ANN@EXAMPLE.COM");
        var byName = await store.FindByNameAsync("ANN@EXAMPLE.COM");

        Assert.That(byEmail?.Email, Is.EqualTo("ann@example.com"));
        Assert.That(byName?.Id, Is.EqualTo(byEmail!.Id));
    }

    /// <summary>A user made the way Identity's register route makes one joins the open tenant, and is timed.</summary>
    [Test]
    public async Task Create_JoinsTheOpenTenant_AndStampsTheTime()
    {
        await using var db = Open(Database);
        using var store = StoreAt(db, "home");
        var user = new AccountUser
        {
            UserName = "bob@example.com",
            Email = "bob@example.com",
            NormalizedUserName = "BOB@EXAMPLE.COM",
            NormalizedEmail = "BOB@EXAMPLE.COM"
        };

        var result = await store.CreateAsync(user);

        var joined = await db.Memberships.Where(m => m.AccountId == user.Id).SingleOrDefaultAsync();
        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.True);
            Assert.That((joined?.TenantId, joined?.Role), Is.EqualTo(("home", MembershipRole.Member)));
            Assert.That(user.CreatedAt, Is.EqualTo(Now));
        });
    }
}
