using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Tenants;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Tenants;

/// <summary>
/// The tenants a person may choose from, by name, and which one they are in, as the browser reads them. Runs when
/// <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class TenantHandlersTests
{
    private const string Database = "louis_agent_test_tenant_routes";

    /// <summary>The product of the test host, at the test server's address.</summary>
    private const string Product = "test";

    private AccountsTestHost _host = null!;

    /// <summary>
    /// Four tenants with the product, one of them paused, one whose product ended and one whose product is yet to
    /// start.
    /// </summary>
    [OneTimeSetUp]
    public async Task StartWithTenants()
    {
        Needed();
        await ResetAsync(Database,
            new Tenant { Id = "t1", Name = "Smith household" },
            new Tenant { Id = "t2", Name = "Acme" },
            new Tenant { Id = "t3", Name = "Bakery", State = TenantState.Paused },
            new Tenant { Id = "t4", Name = "Clinic" },
            new Tenant { Id = "t5", Name = "Depot" },
            new Tenant { Id = "t6", Name = "Estate" });
        await using (var db = Open(Database))
        {
            db.TenantProducts.AddRange(((string[])["t1", "t2", "t3", "t4"])
                .Select(tenant => new TenantProduct(tenant, Product, Now)));
            db.TenantProducts.Add(new TenantProduct("t5", Product, Now) { Until = Now.AddDays(1) });
            db.TenantProducts.Add(new TenantProduct("t6", Product, DateTimeOffset.UtcNow.AddYears(1)));
            await db.SaveChangesAsync();
        }

        _host = await AccountsTestHost.StartAsync(Database, openTenant: null);
    }

    /// <summary>Stops the host and drops its database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>
    /// A person's own are listed by name, none marked while they are in several and chose none, and the ones nobody can
    /// work in now are left out.
    /// </summary>
    [Test]
    public async Task ThePersonsOwn_AreListedByName_AndNoneIsMarkedYet()
    {
        using var browser = await SignInNewAsync("several", "t1", "t2", "t3", "t5", "t6");

        var tenants = await ListAsync(browser);

        Assert.That(tenants, Is.EqualTo(new[]
        {
            new TenantChoice("t2", "Acme", false),
            new TenantChoice("t1", "Smith household", false)
        }));
    }

    /// <summary>The one they choose is marked from then on, and the account says they are in it.</summary>
    [Test]
    public async Task TheChosenOne_IsMarked_AndTheAccountIsInIt()
    {
        using var browser = await SignInNewAsync("chooser", "t1", "t2");
        var before = await ReadAccountAsync(browser);

        using var chosen = await browser.PutAsJsonAsync("/account/tenant", new ChooseTenantBody("t1"), AccountJson.Web);
        var after = await ReadAccountAsync(browser);
        using var renamed = await browser.PutAsJsonAsync("/account/profile", new ProfileBody("Cho"), AccountJson.Web);
        var profile = await renamed.Content.ReadFromJsonAsync<AccountInfo>(AccountJson.Web);

        Assert.Multiple(async () =>
        {
            Assert.That(before.TenantId, Is.Null);
            Assert.That(chosen.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(after.TenantId, Is.EqualTo("t1"));
            Assert.That(profile!.TenantId, Is.EqualTo("t1"));
            Assert.That((await ListAsync(browser)).Single(tenant => tenant.Chosen).Id, Is.EqualTo("t1"));
        });
    }

    /// <summary>With one, they are in it without choosing, whatever else of theirs is paused.</summary>
    [Test]
    public async Task TheOnlyOne_IsTheirsWithoutChoosing()
    {
        using var browser = await SignInNewAsync("single", "t3", "t4");

        var account = await ReadAccountAsync(browser);

        Assert.Multiple(async () =>
        {
            Assert.That(account.TenantId, Is.EqualTo("t4"));
            Assert.That(await ListAsync(browser), Is.EqualTo(new[] { new TenantChoice("t4", "Clinic", true) }));
        });
    }

    /// <summary>Somebody in none gets an empty list, and is in none.</summary>
    [Test]
    public async Task InNone_TheListIsEmpty()
    {
        using var browser = await SignInNewAsync("none");

        var account = await ReadAccountAsync(browser);

        Assert.Multiple(async () =>
        {
            Assert.That(account.TenantId, Is.Null);
            Assert.That(await ListAsync(browser), Is.Empty);
        });
    }

    /// <summary>
    /// A name written another way that the database takes for the same is kept as the tenant's own id, so nothing
    /// later reads two.
    /// </summary>
    [Test]
    public async Task AnIdInOtherLetters_IsKeptAsTheTenantsOwn()
    {
        using var browser = await SignInNewAsync("letters", "t1", "t2");

        using var chosen = await browser.PutAsJsonAsync("/account/tenant", new ChooseTenantBody("T1"), AccountJson.Web);

        Assert.Multiple(async () =>
        {
            Assert.That(chosen.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((await ReadAccountAsync(browser)).TenantId, Is.EqualTo("t1"));
        });
    }

    /// <summary>Both routes are a signed-in person's.</summary>
    [Test]
    public async Task WithoutASignIn_BothAre401()
    {
        using var stranger = _host.PlainClient();

        using var list = await stranger.GetAsync("/account/tenants");
        using var choice = await stranger.PutAsJsonAsync("/account/tenant", new ChooseTenantBody("t1"),
            AccountJson.Web);

        Assert.Multiple(() =>
        {
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(choice.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>The browser of a new person in these tenants, signed in.</summary>
    private async Task<HttpClient> SignInNewAsync(string name, params string[] tenants)
    {
        const string password = "Long-enough-1";
        var person = User($"{name}@example.com");
        person.EmailConfirmed = true;
        person.SecurityStamp = Guid.NewGuid().ToString();
        person.PasswordHash = new PasswordHasher<AccountUser>().HashPassword(person, password);
        await using (var db = Open(Database))
        {
            db.Users.Add(person);
            db.Memberships.AddRange(tenants.Select(tenant => new Membership(person.Id, tenant)));
            await db.SaveChangesAsync();
        }

        var browser = _host.NewBrowser();
        await AccountsTestHost.SignInAsync(browser, person.Email!, password);
        return browser;
    }

    /// <summary>What the list route answers.</summary>
    private static async Task<IReadOnlyList<TenantChoice>> ListAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<TenantChoicesReply>("/account/tenants", AccountJson.Web))!.Tenants;

    /// <summary>Who the account says they are.</summary>
    private static async Task<AccountInfo> ReadAccountAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web))!;
}
