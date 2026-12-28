using System.Net;
using LouisAgent.Web.Accounts.Client.Menu;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Accounts.Tests.Components;
using LouisAgent.Web.Accounts.Tests.Failures;
using LouisAgent.Web.Components.Chat.Header.Menu;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Client.Menu;

/// <summary>The seam's real side: who the API says is here, the site's words, and sign out through the API.</summary>
public class AccountMenuTests
{
    [Test]
    public async Task ASignedInPerson_IsNamed_AndSignsOutAtTheApi()
    {
        var (ctx, handler) = AccountTestContext.New(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal)
                ? AccountTestContext.Reply(HttpStatusCode.OK, AccountTestContext.Ann)
                : AccountTestContext.Reply(HttpStatusCode.NoContent));
        using var _ = ctx;
        var menu = ctx.Services.GetRequiredService<IAccountMenu>();
        bool changed = false;
        menu.Changed += () => changed = true;

        await menu.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(menu, Is.InstanceOf<AccountMenu>());
            Assert.That(menu.Enabled, Is.True);
            Assert.That(menu.SignedIn, Is.True);
            Assert.That(menu.Name, Is.EqualTo("Ann"));
            Assert.That(menu.Email, Is.EqualTo("ann@x.test"));
            Assert.That(menu.SignInLabel, Is.EqualTo("Sign in"));
            Assert.That(changed, Is.True);
        });

        await menu.SignOutAsync();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Select(r => r.Url), Does.Contain("http://localhost/account/logout"));
            Assert.That(menu.SignedIn, Is.False);
        });
    }

    /// <summary>
    /// A sign-out that got no answer signed nobody out: the menu lets nothing through, and the profile says it.
    /// </summary>
    [Test]
    public async Task ASignOutWithoutAnAnswer_StaysSignedIn_AndGoesToTheProfile(
        [ValueSource(typeof(FailureReplies), nameof(FailureReplies.OfAnyCall))] Failure failure)
    {
        using var page = new TenantsHost { Me = TenantsHost.Person("ann", "own") };
        page.Instead = request => request.RequestUri!.AbsolutePath == "/account/logout" ? failure.Meet() : null;
        await page.State.LoadAsync();

        Assert.DoesNotThrowAsync(() => page.Menu.SignOutAsync());

        Assert.That((page.State.SignedIn, page.Went.Single().Uri), Is.EqualTo((true, "profile?failed=signout")));
    }

    [Test]
    public async Task AGuest_IsNobody_OnASiteWithAccounts()
    {
        // Nobody is signed in, but the API has accounts: the providers' list answers.
        var (ctx, _) = AccountTestContext.New(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/me", StringComparison.Ordinal)
                ? AccountTestContext.Reply(HttpStatusCode.Unauthorized)
                : AccountTestContext.Reply(HttpStatusCode.OK, """{"providers":[]}"""));
        using var __ = ctx;
        var menu = ctx.Services.GetRequiredService<IAccountMenu>();

        await menu.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(menu.Enabled, Is.True);
            Assert.That(menu.SignedIn, Is.False);
            Assert.That(menu.Name, Is.Null);
        });
    }

    /// <summary>The API says which one the person is in, and there is a switch only with more than one.</summary>
    [TestCase(false, "Wobbly Teapot House")]
    [TestCase(true, "Wobbly Teapot House", "Jelly Lighthouse Lodge")]
    public async Task ItNamesTheTenantTheyAreIn_AndWhetherThereAreMore(bool hasSeveral, params string[] own)
    {
        using var page = new TenantsHost
        {
            Me = TenantsHost.Person("ann", "Wobbly Teapot House"),
            Tenants = TenantsHost.Own(own)
        };
        var before = (page.Menu.TenantName, page.Menu.HasSeveralTenants);
        string? saidBefore = page.Menu.UsingNow;
        var drawn = new List<string?>();
        page.Menu.Changed += () => drawn.Add(page.Menu.TenantName);

        await page.Menu.LoadAsync();
        await page.Menu.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(((string?)null, false)), "nothing before it is read");
            Assert.That(page.Menu.TenantName, Is.EqualTo("Wobbly Teapot House"));
            Assert.That((saidBefore, page.Menu.UsingNow),
                Is.EqualTo(((string?)null, "You're using Wobbly Teapot House.")));
            Assert.That(page.Menu.HasSeveralTenants, Is.EqualTo(hasSeveral));
            Assert.That(drawn.LastOrDefault(), Is.EqualTo("Wobbly Teapot House"), "the menu draws again with it");
            Assert.That(page.Asked.Count(route => route == "account/tenants"), Is.EqualTo(1));
        });
    }

    /// <summary>A read that failed shows nothing and stops nothing, and the next one may work.</summary>
    [Test]
    public async Task ATenantThatCannotBeRead_IsNotNamed()
    {
        using var page = new TenantsHost
        {
            Me = TenantsHost.Person("ann", "Wobbly Teapot House"),
            Tenants = (HttpStatusCode.InternalServerError, "")
        };

        await page.Menu.LoadAsync();
        var failed = (page.Menu.TenantName, page.Menu.HasSeveralTenants);
        page.Tenants = TenantsHost.Own("Wobbly Teapot House", "Jelly Lighthouse Lodge");
        await page.Menu.LoadAsync();

        Assert.That(failed, Is.EqualTo(((string?)null, false)));
        Assert.That((page.Menu.TenantName, page.Menu.HasSeveralTenants), Is.EqualTo(("Wobbly Teapot House", true)));
    }

    /// <summary>One person's tenants are never named to the next who signs in on the page, nor to a guest.</summary>
    [Test]
    public async Task ThePersonBefore_IsNotTheOneNow()
    {
        using var page = new TenantsHost
        {
            Me = TenantsHost.Person("ann", "Wobbly Teapot House"),
            Tenants = TenantsHost.Own("Wobbly Teapot House", "Jelly Lighthouse Lodge")
        };
        await page.Menu.LoadAsync();

        page.State.Clear();
        var signedOut = (page.Menu.TenantName, page.Menu.HasSeveralTenants);
        page.Me = TenantsHost.Person("ben", "Marmalade Farm");
        page.Tenants = TenantsHost.Own("Marmalade Farm");
        await page.State.LoadAsync();
        var signedIn = (page.Menu.TenantName, page.Menu.HasSeveralTenants);
        await page.Menu.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(signedOut, Is.EqualTo(((string?)null, false)));
            Assert.That(signedIn, Is.EqualTo(((string?)null, false)));
            Assert.That((page.Menu.TenantName, page.Menu.HasSeveralTenants), Is.EqualTo(("Marmalade Farm", false)));
        });
    }

    /// <summary>Tenants are asked for once somebody is signed in, never for a guest nor without accounts.</summary>
    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.NotFound)]
    public async Task ForAGuest_NoTenantIsAskedFor(HttpStatusCode accounts)
    {
        using var page = new TenantsHost { Accounts = accounts };

        await page.Menu.LoadAsync();

        Assert.That(page.Asked, Does.Not.Contain("account/tenants"));
        Assert.That(page.Menu.TenantName, Is.Null);
    }
}
