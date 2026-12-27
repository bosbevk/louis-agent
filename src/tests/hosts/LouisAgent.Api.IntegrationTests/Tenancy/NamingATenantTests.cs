using System.Net;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy;

/// <summary>
/// Naming a tenant gives nothing: whichever way a call names one, a person works only in a tenant the database says is
/// theirs for this product now. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class NamingATenantTests
{
    private const string Database = "louis_agent_test_naming_a_tenant";
    private TenancyHost _host = null!;

    /// <summary>A home and a company with both products, and a company with only the second.</summary>
    [OneTimeSetUp]
    public async Task StartWithTwoCustomers()
    {
        Needed();
        await DropAsync(Database);
        _host = await StartAsync(Database);
        await _host.AddTenantAsync("smith", One, Two);
        await _host.AddTenantAsync("acme", One, Two);
        await _host.AddTenantAsync("only-two", Two);
        await _host.AddPersonAsync("sam", "smith");
        await _host.AddPersonAsync("bea", "smith", "acme", "only-two");
        await _host.AddPersonAsync("nobody");
    }

    /// <summary>Stops the host and drops its database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>
    /// An address says only which product is asked for, even when its name is a tenant's: there too a person finds
    /// their own, and one that names nothing here answers nothing.
    /// </summary>
    [TestCase(OneAddress, "one/smith")]
    [TestCase(AcmesAddress, "one/smith")]
    [TestCase(TwoAddress, "two/smith")]
    public async Task InTheHost_OpensOnlyMyOwn(string address, string scope)
    {
        using var browser = _host.OpenBrowser(address);
        await browser.SignInAsync("sam");

        Assert.Multiple(async () =>
        {
            Assert.That(await browser.ReadScopeAsync(), Is.EqualTo(scope));
            Assert.That(await browser.ListTenantsAsync(), Is.EqualTo(new[] { "smith" }));
        });
    }

    /// <summary>At an address no product lists there is no account route, and no work to be let into.</summary>
    [Test]
    public async Task InAnUnlistedHost_OpensNothing()
    {
        using var mine = _host.OpenBrowser();
        await mine.SignInAsync("sam");
        using var elsewhere = _host.OpenBrowser(UnlistedAddress);
        elsewhere.SignIn = mine.SignIn;

        using var tenants = await elsewhere.SendAsync(HttpMethod.Get, "/account/tenants");
        using var chosen = await elsewhere.ChooseAsync("smith");

        Assert.Multiple(async () =>
        {
            Assert.That(tenants.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(chosen.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await elsewhere.ReadScopeAsync(), Is.EqualTo("404"));
        });
    }

    /// <summary>A header that names a tenant changes nothing, for somebody with one or with none.</summary>
    [TestCase("sam", "one/smith")]
    [TestCase("nobody", "404")]
    public async Task InAHeader_IsIgnored(string person, string scope)
    {
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync(person);

        Assert.That(await browser.ReadScopeAsync(tenantHeader: "acme"), Is.EqualTo(scope));
    }

    /// <summary>The shared key beside a sign-in gives a person no more than they have, here nothing.</summary>
    [Test]
    public async Task WithTheSharedKey_APersonInNoTenant_IsStillInNone()
    {
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync("nobody");
        browser.Headers["x-api-key"] = ApiKey;

        Assert.That(await browser.ReadScopeAsync(), Is.EqualTo("404"));
    }

    /// <summary>
    /// A tenant that isn't this person's here now isn't found: another's, a made-up one, a paused one, one without
    /// this product, one whose product ended, and no name at all. Every answer is the same, and the sign-in stays.
    /// </summary>
    [TestCase("others")]
    [TestCase("made-up")]
    [TestCase("paused")]
    [TestCase("other-product")]
    [TestCase("ended")]
    [TestCase("")]
    [TestCase(" ")]
    [TestCase(null)]
    public async Task InABody_IsNotFound(string? tenant)
    {
        await AddTheOnesOutOfReachAsync();
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync("ivy");
        string before = browser.SignIn!;

        using var answer = await browser.ChooseAsync(tenant);

        Assert.Multiple(async () =>
        {
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await answer.Content.ReadAsStringAsync(), Is.Empty, "it says nothing of why");
            Assert.That(TenancyBrowser.SetBy(answer), Is.Empty);
            Assert.That(browser.SignIn, Is.EqualTo(before));
            Assert.That(await browser.ReadScopeAsync(), Is.EqualTo("one/smith"));
        });
    }

    /// <summary>Choosing one of my own works, and the next call is that one's.</summary>
    [Test]
    public async Task MyOwn_IsChosen_AndTheNextCallIsThere()
    {
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync("bea");
        string before = await browser.ReadScopeAsync();

        using var answer = await browser.ChooseAsync("acme");

        Assert.Multiple(async () =>
        {
            Assert.That(before, Is.EqualTo("404"), "in several and none chosen, she is in none");
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(await browser.ReadScopeAsync(), Is.EqualTo("one/acme"));
        });
    }

    /// <summary>A sign-in somebody changed anywhere, by one letter, is no sign-in at all.</summary>
    [TestCase(0.05)]
    [TestCase(0.4)]
    [TestCase(0.65)]
    [TestCase(0.9)]
    public async Task InAChangedCookie_IsNotSignedIn(double place)
    {
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync("sam");
        char[] letters = browser.SignIn!.ToCharArray();
        int at = (int)(letters.Length * place);
        letters[at] = letters[at] == 'A' ? 'B' : 'A';
        browser.SignIn = new string(letters);

        using var me = await browser.SendAsync(HttpMethod.Get, "/account/me");

        Assert.Multiple(async () =>
        {
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(await browser.ReadScopeAsync(), Is.EqualTo("401"));
        });
    }

    /// <summary>
    /// What changed in the database counts on the very next call, though the sign-in still remembers the choice: taken
    /// out of the tenant, the tenant paused, or its product gone. Nobody is moved to the tenant they have left.
    /// </summary>
    [TestCase("left")]
    [TestCase("stopped")]
    [TestCase("unpaid")]
    public async Task InAnOldCookie_IsRefusedAtOnce(string tenant)
    {
        string person = $"in-{tenant}";
        await _host.AddTenantAsync(tenant, One);
        await _host.AddPersonAsync(person, tenant, "smith");
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync(person);
        using var chosen = await browser.ChooseAsync(tenant);
        string before = await browser.ReadScopeAsync();

        await _host.ChangeAsync(db => TakeAwayAsync(db, tenant));

        Assert.Multiple(async () =>
        {
            Assert.That(before, Is.EqualTo($"one/{tenant}"));
            Assert.That(await browser.ReadScopeAsync(), Is.EqualTo("404"));
            Assert.That(await browser.ListTenantsAsync(), Is.EqualTo(new[] { "smith" }));
        });
    }

    /// <summary>
    /// A choice stays when Identity renews the sign-in: by itself after half an hour, and at once when something of
    /// the account changes.
    /// </summary>
    [Test]
    public async Task TheChoice_OutlivesARefreshedCookie()
    {
        await _host.AddPersonAsync("rae", "smith", "acme");
        await _host.ChangeAsync(db => AddProviderAsync(db, "rae"));
        using var browser = _host.OpenBrowser();
        await browser.SignInAsync("rae");
        using var chosen = await browser.ChooseAsync("acme");
        string first = browser.SignIn!;

        _host.Clock.Advance(TimeSpan.FromMinutes(31));
        string afterHalfAnHour = await browser.ReadScopeAsync();
        string second = browser.SignIn!;
        using var unlinked = await browser.SendAsync(HttpMethod.Delete, "/account/external/google");
        string third = browser.SignIn!;

        Assert.Multiple(async () =>
        {
            Assert.That(second, Is.Not.EqualTo(first), "Identity renewed it after half an hour");
            Assert.That(afterHalfAnHour, Is.EqualTo("one/acme"));
            Assert.That(await browser.ReadScopeAsync(), Is.EqualTo("one/acme"));
            Assert.That(unlinked.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(third, Is.Not.EqualTo(second), "and again when the account changed");
        });
    }

    /// <summary>Ivy, whose own tenant is Smith, and the tenants she can't choose here, added once.</summary>
    private async Task AddTheOnesOutOfReachAsync()
    {
        bool isThere = false;
        await _host.ChangeAsync(async db => isThere = await db.Users.AnyAsync(user => user.Id == "ivy"));
        if (isThere) return;

        await _host.AddTenantAsync("others", One);
        await _host.AddTenantAsync("paused", One);
        await _host.AddTenantAsync("other-product", Two);
        await _host.AddTenantAsync("ended", One);
        await _host.AddPersonAsync("ivy", "smith", "paused", "other-product", "ended");
        await _host.ChangeAsync(async db =>
        {
            (await db.Tenants.SingleAsync(tenant => tenant.Id == "paused")).State = TenantState.Paused;
            (await db.TenantProducts.SingleAsync(row => row.TenantId == "ended")).Until = _host.Clock.GetUtcNow();
        });
    }

    /// <summary>Takes the tenant away from its person, in the way its name says.</summary>
    private async Task TakeAwayAsync(AccountsDbContext db, string tenant)
    {
        switch (tenant)
        {
            case "left":
                db.Memberships.Remove(await db.Memberships.SingleAsync(row => row.TenantId == tenant)); break;
            case "stopped":
                (await db.Tenants.SingleAsync(row => row.Id == tenant)).State = TenantState.Paused; break;
            default:
                (await db.TenantProducts.SingleAsync(row => row.TenantId == tenant)).Until = _host.Clock.GetUtcNow();
                break;
        }
    }

    /// <summary>Links Google to the person, so unlinking it renews their sign-in.</summary>
    private static Task AddProviderAsync(AccountsDbContext db, string person)
    {
        db.UserLogins.Add(new IdentityUserLogin<string>
        {
            UserId = person,
            LoginProvider = "google",
            ProviderKey = $"google-{person}"
        });
        return Task.CompletedTask;
    }
}
