using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using LouisAgent.Testing.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Tenants;

/// <summary>
/// The start makes the tenants the products name and gives each its products, and tells of a tenant whose people have
/// none. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class ProductTenantsDatabaseTests
{
    private const string Database = "puls_accounts_test_product_tenants";

    [SetUp]
    public async Task StartWithNoDatabase()
    {
        Needed();
        await DropAsync(Database);
    }

    [TearDown]
    public Task DropTheTestDatabase() => DropAsync(Database);

    /// <summary>
    /// Each open tenant and each operator's product's tenant is there, with every product that names it; a product
    /// that names none makes none.
    /// </summary>
    [Test]
    public async Task EachProductsTenant_IsMade_AndHasItsProducts()
    {
        var others = new Dictionary<string, string?>
        {
            ["Products:second:Hosts:0"] = "second.example",
            ["Products:second:OpenTenant"] = "home",
            ["Products:invited:Hosts:0"] = "invited.example",
            ["Products:workshop:Hosts:0"] = "workshop.example",
            ["Products:workshop:Audience"] = "operator",
            ["Products:workshop:Tenant"] = "operator"
        };
        await using var host = await AccountsTestHost.StartAsync(Database, otherProducts: others);

        await using var db = Open(Database);
        var tenants = await db.Tenants.OrderBy(t => t.Id).ToListAsync();
        var products = await db.TenantProducts.OrderBy(p => p.TenantId).ThenBy(p => p.ProductId).ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(tenants.Select(t => (t.Id, t.Name, t.State)), Is.EqualTo(new[]
                { ("home", "home", TenantState.Active), ("operator", "operator", TenantState.Active) }));
            Assert.That(products.Select(p => (p.TenantId, p.ProductId)), Is.EqualTo(new[]
                { ("home", "second"), ("home", "test"), ("operator", "workshop") }));
            Assert.That(products.Select(p => p.Until), Has.All.Null);
            Assert.That(products.Select(p => p.Since),
                Has.All.EqualTo(DateTimeOffset.UtcNow).Within(TimeSpan.FromMinutes(1)));
        });
    }

    /// <summary>
    /// A tenant that has people and no product is told at each start: one no product names, and one whose product was
    /// taken away. One with nobody in it isn't, nor one that keeps its product a while yet, and no line holds an email.
    /// </summary>
    [Test]
    public async Task ATenantLeftWithoutAProduct_IsTold()
    {
        await (await AccountsTestHost.StartAsync(Database)).DisposeAsync();
        var (ann, ben) = (User("ann@example.com"), User("ben@example.com"));
        await using (var db = Open(Database))
        {
            db.Tenants.AddRange(Named("acme"), Named("empty"), Named("until-later"));
            db.Users.AddRange(ann, ben);
            db.Memberships.AddRange(new Membership(ann.Id, "home"), new Membership(ann.Id, "acme"),
                new Membership(ben.Id, "acme"), new Membership(ann.Id, "until-later"));
            db.TenantProducts.Add(new TenantProduct("until-later", "test", Now)
            { Until = DateTimeOffset.UtcNow.AddDays(1) });
            await db.SaveChangesAsync();
        }

        var first = new KeptLog();
        await (await AccountsTestHost.StartAsync(Database, log: first)).DisposeAsync();
        await using (var db = Open(Database))
        {
            (await db.TenantProducts.SingleAsync(p => p.TenantId == "home")).Until = Now;
            await db.SaveChangesAsync();
        }

        var second = new KeptLog();
        await (await AccountsTestHost.StartAsync(Database, log: second)).DisposeAsync();

        const string acme = "The tenant acme has 2 member(s) and no product";
        const string home = "The tenant home has 1 member(s) and no product";
        Assert.Multiple(() =>
        {
            Assert.That(Told(first), Is.EqualTo(new[] { acme }));
            Assert.That(Told(second), Is.EqualTo(new[] { acme, home }));
            Assert.That(second.LinesFrom(LogLevel.Trace), Has.None.Contains("example.com").IgnoreCase);
        });
    }

    /// <summary>A product that names no open tenant takes a new account into none, and its sign-in says so.</summary>
    [Test]
    public async Task ANewAccount_AtAProductWithNoOpenTenant_JoinsNone()
    {
        await using var host = await AccountsTestHost.StartAsync(Database, openTenant: null);
        await host.SignUpAsync("ann@example.com", "Long-enough-1");

        var me = await host.Client.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web);
        await using var db = Open(Database);
        Assert.That(me!.TenantId, Is.Null);
        Assert.That(await db.Memberships.CountAsync(), Is.Zero);
    }

    /// <summary>
    /// A site by invitation names its tenant as the open one for a single start. Once the setting is empty again the
    /// tenant keeps the product and its people, and whoever registers joins nobody.
    /// </summary>
    [Test]
    public async Task AnOpenTenantTakenOutOfTheSettings_KeepsItsProduct()
    {
        await using (var open = await AccountsTestHost.StartAsync(Database))
            await open.SignUpAsync("ann@example.com", "Long-enough-1");

        var log = new KeptLog();
        await using (var closed = await AccountsTestHost.StartAsync(Database, openTenant: "", log: log))
            await closed.SignUpAsync("ben@example.com", "Long-enough-1");

        await using var db = Open(Database);
        var product = await db.TenantProducts.SingleAsync();
        var membership = await db.Memberships.SingleAsync();
        var people = await db.Users.ToDictionaryAsync(user => user.Id, user => user.Email);
        Assert.Multiple(() =>
        {
            Assert.That((product.TenantId, product.ProductId), Is.EqualTo(("home", "test")));
            Assert.That(product.Until, Is.Null, "nobody took it away");
            Assert.That(people, Has.Count.EqualTo(2));
            Assert.That((membership.TenantId, people[membership.AccountId]), Is.EqualTo(("home", "ann@example.com")));
            Assert.That(Told(log), Is.Empty);
        });
    }

    /// <summary>A tenant that goes by its id.</summary>
    private static Tenant Named(string id) => new()
    {
        Id = id,
        Name = id
    };

    /// <summary>What the start said of tenants with no product, the first sentence of each line.</summary>
    private static IEnumerable<string> Told(KeptLog log) => log.LinesFrom(LogLevel.Warning)
        .Where(line => line.Contains("no product")).Select(line => line.Split('.')[0]);
}
