using System.Net;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Pages;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Arrival;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Accounts.Tests.Access.Keys;

/// <summary>
/// An admin key this browser kept from before the host had accounts: whichever page opens first, it is out of the
/// browser as soon as there are known to be accounts, and until then it is sent nowhere.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public class KeptAdminKeyTests
{
    private const string Kept = "kept-key";

    /// <summary>What opens first in a browser.</summary>
    public enum FirstOpened
    {
        Login,
        Profile,
        Choose,
        NoAccess,
        Landing,
        ChatsMenu,
        Admin
    }

    /// <summary>
    /// With accounts it goes, from the browser and from this page. A host without them keeps it, and so does one that
    /// gave no answer, since nothing is known then.
    /// </summary>
    [Test]
    public async Task AKeptKey_GoesOnceThereAreAccounts_WhicheverPageOpened([Values] FirstOpened first,
        [Values(HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.InternalServerError)]
        HttpStatusCode accounts,
        [Values] bool isStoreReadFirst)
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser) { Accounts = accounts };
        if (first is not (FirstOpened.Login or FirstOpened.Landing)) page.Me = TenantsHost.Person("ann", "own");
        if (isStoreReadFirst) await page.Store.LoadAsync();

        await OpenAsync(page, first);
        Assert.That(() => page.Asked, Does.Contain("account/providers").After(2000, 10), "the accounts are asked");
        if (!isStoreReadFirst) await page.Store.LoadAsync();

        string? left = accounts == HttpStatusCode.OK ? null : Kept;
        Assert.That(() => (InTheBrowser(browser), page.Settings.AdminKey), Is.EqualTo((left, left)).After(500, 10));
    }

    /// <summary>
    /// A page that shows nothing of accounts, and only calls the API, finds out about them for the sake of the key.
    /// </summary>
    [Test]
    public async Task OnAPageThatOnlyCallsTheApi_AKeptKeyGoes()
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser);
        await page.Store.LoadAsync();

        await page.Api.GetTextAsync("v1/model");

        Assert.That((InTheBrowser(browser), page.Settings.AdminKey), Is.EqualTo(((string?)null, (string?)null)));
    }

    /// <summary>A visitor who kept no key is asked nothing more for it, on a landing page or by a call.</summary>
    [Test]
    public async Task WithNoKeyKept_NothingIsAskedForIt()
    {
        using var page = new TenantsHost();
        await page.Store.LoadAsync();

        page.Draw<ArrivalNotice>();
        await page.Api.GetTextAsync("v1/model");

        Assert.That(page.Asked, Is.EqualTo(new[] { "v1/model" }));
    }

    /// <summary>
    /// Somebody who signs in on a page that couldn't read the accounts at first shows that there are some.
    /// </summary>
    [Test]
    public async Task ASignIn_AfterAReadWithoutAnAnswer_TakesTheKeyAway()
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser) { Accounts = HttpStatusCode.InternalServerError };
        await page.Store.LoadAsync();
        await page.State.LoadAsync();

        page.State.Set(new("ann", "own", "ann@x.test", "Ann", true, [], true));

        Assert.That((InTheBrowser(browser), page.Settings.AdminKey), Is.EqualTo(((string?)null, (string?)null)));
    }

    /// <summary>That there are accounts is enough: the key goes also when who is signed in can't be read.</summary>
    [Test]
    public async Task WhereThePersonCannotBeRead_TheKeyGoesAllTheSame()
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser) { Me = (HttpStatusCode.InternalServerError, "") };
        await page.Store.LoadAsync();

        await page.State.LoadAsync();

        Assert.That(page.State.Loaded, Is.False);
        Assert.That((InTheBrowser(browser), page.Settings.AdminKey), Is.EqualTo(((string?)null, (string?)null)));
    }

    /// <summary>
    /// A tab that was open while the host got its accounts learns of them from the first admin call that is refused.
    /// Its key goes then, no key box is left, and no later call carries it.
    /// </summary>
    [Test]
    public async Task ATabOpenSinceBeforeTheAccounts_LosesItsKeyAtTheFirstRefusal()
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser) { Accounts = HttpStatusCode.NotFound };
        await page.Store.LoadAsync();
        var before = await page.Access.ReadAdminDoorAsync();

        page.Accounts = HttpStatusCode.OK;
        page.Admin = HttpStatusCode.Unauthorized;
        Assert.ThrowsAsync<AgentApiException>(() => page.Api.GetTextAsync("v1/admin/overview"));
        page.Keys.Clear();
        Assert.ThrowsAsync<AgentApiException>(() => page.Api.GetTextAsync("v1/admin/overview"));

        Assert.Multiple(() =>
        {
            Assert.That((before, page.Access.AdminDoor), Is.EqualTo((AdminDoor.Key, AdminDoor.NotThere)));
            Assert.That((InTheBrowser(browser), page.Settings.AdminKey), Is.EqualTo(((string?)null, (string?)null)));
            Assert.That(page.Keys, Is.Not.Empty.And.All.Null);
        });
    }

    /// <summary>
    /// A wrong key on a host without accounts is refused too: the accounts are looked for again, the key stays for its
    /// box, and nothing is told to have changed.
    /// </summary>
    [Test]
    public async Task ARefusedKey_WithoutAccounts_Stays_AndNothingIsToldToHaveChanged()
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser)
        {
            Accounts = HttpStatusCode.NotFound,
            Admin = HttpStatusCode.Unauthorized
        };
        await page.Store.LoadAsync();
        await page.Access.ReadAdminDoorAsync();
        int told = 0;
        page.State.Changed += () => told++;

        Assert.ThrowsAsync<AgentApiException>(() => page.Api.GetTextAsync("v1/admin/overview"));

        Assert.That((InTheBrowser(browser), page.Settings.AdminKey, told), Is.EqualTo((Kept, Kept, 0)));
        Assert.That(page.Asked.Count(route => route == "account/providers"), Is.EqualTo(2));
    }

    /// <summary>
    /// Until there is an answer about the accounts, and after it, no call carries the kept key: not to the chat's
    /// routes, not to the admin's, not to open a chat and not to the accounts themselves.
    /// </summary>
    [Test]
    public async Task AKeptKey_IsSentNowhere()
    {
        using var page = new TenantsHost(BrowserWithAKey()) { Accounts = HttpStatusCode.InternalServerError };
        await page.Store.LoadAsync();

        await CallEverywhereAsync(page);
        string? whileUnknown = page.Settings.AdminKey;
        page.Accounts = HttpStatusCode.OK;
        await CallEverywhereAsync(page);

        Assert.Multiple(() =>
        {
            Assert.That(whileUnknown, Is.EqualTo(Kept), "it was still there to send");
            Assert.That(page.Asked, Does.Contain("v1/admin/overview").And.Contain("v1/sessions"));
            Assert.That(page.Keys, Is.All.Null);
        });
    }

    /// <summary>Opens what is opened first: a page, the menu that every chat draws, or the admin's door.</summary>
    private static async Task OpenAsync(TenantsHost page, FirstOpened first)
    {
        switch (first)
        {
            case FirstOpened.Login: page.Draw<LoginPage>(); break;
            case FirstOpened.Profile: page.Draw<ProfilePage>(); break;
            case FirstOpened.Choose: page.Draw<WhichOnePage>(); break;
            case FirstOpened.NoAccess: page.Draw<NoAccessPage>(); break;
            case FirstOpened.Landing: page.Draw<ArrivalNotice>(); break;
            case FirstOpened.ChatsMenu: await page.Menu.LoadAsync(); break;
            default: await page.Access.ReadAdminDoorAsync(); break;
        }
    }

    /// <summary>Calls the admin, the chat's routes and the opening of a chat, one after another.</summary>
    private static async Task CallEverywhereAsync(TenantsHost page)
    {
        await page.Api.GetTextAsync("v1/admin/overview");
        await page.Api.GetTextAsync("v1/model");
        await page.Api.CreateSessionAsync([]);
    }

    /// <summary>A browser that kept an admin key.</summary>
    private static TabStorage BrowserWithAKey() => new() { Kept = { [ChatStore.AdminKeyKey] = Kept } };

    /// <summary>The admin key this browser still keeps.</summary>
    private static string? InTheBrowser(TabStorage browser) => browser.Kept.GetValueOrDefault(ChatStore.AdminKeyKey);
}
