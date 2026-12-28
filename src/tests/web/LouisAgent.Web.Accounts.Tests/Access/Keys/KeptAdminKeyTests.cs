using System.Net;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Pages;
using LouisAgent.Web.Accounts.Tests.Components;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Arrival;
using LouisAgent.Web.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Tests.Access.Keys;

/// <summary>
/// The keys this browser kept from before the host had accounts, the admin's and the chat's: whichever page opens
/// first, they are out of the browser as soon as there are known to be accounts, and until then they are sent nowhere.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public class KeptAdminKeyTests
{
    /// <summary>What <see cref="KeysLeft"/> says while both are kept, and once neither is.</summary>
    private const string BothKept = "admin-key chat-key, admin-key chat-key", NoneLeft = "- -, - -";

    private const string Landing = "the landing page", ChatsMenu = "the chat's menu", AdminsDoor = "the admin's door";

    private const string FirstCall = "a page that only calls the API";

    /// <summary>Every page this library routes to, found by its route, so a new one can't be left out.</summary>
    private static Type[] Pages =>
    [
        .. typeof(LoginPage).Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(RouteAttribute), inherit: false))
            .OrderBy(type => type.Name)
    ];

    /// <summary>What opens first in a browser.</summary>
    private static IEnumerable<string> WaysIn => [.. Pages.Select(page => page.Name), Landing, ChatsMenu, AdminsDoor];

    /// <summary>
    /// With accounts both go, from the browser and from this page. A host without them keeps them, and so does one that
    /// gave no answer, since nothing is known then.
    /// </summary>
    [Test]
    public async Task AKeptKey_GoesOnceThereAreAccounts_WhicheverPageOpened(
        [ValueSource(nameof(WaysIn))] string first,
        [Values(HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.InternalServerError)]
        HttpStatusCode accounts,
        [Values] bool isStoreReadFirst)
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser) { Accounts = accounts };
        if (!IsOpenedByAGuest(first)) page.Me = TenantsHost.Person("ann", "own");
        if (isStoreReadFirst) await page.Store.LoadAsync();

        await OpenAsync(page, first);
        Assert.That(() => page.Asked, Does.Contain("account/providers").After(2000, 10), "the accounts are asked");
        if (!isStoreReadFirst) await page.Store.LoadAsync();

        string left = accounts == HttpStatusCode.OK ? NoneLeft : BothKept;
        Assert.That(() => KeysLeft(browser, page), Is.EqualTo(left).After(500, 10));
        Assert.That(page.Keys, Is.All.Null, "no call carries one");
    }

    /// <summary>
    /// Where only the chat's key is kept it goes the same way: on a landing page, on a page of the accounts, and with
    /// a page's first call, which doesn't carry it.
    /// </summary>
    [TestCase(Landing)]
    [TestCase(nameof(ForgotPasswordPage))]
    [TestCase(FirstCall)]
    public async Task TheChatsKeyAlone_GoesToo(string first)
    {
        var browser = new TabStorage { Kept = { [ChatStore.ApiKeyKey] = "chat-key" } };
        using var page = new TenantsHost(browser);
        await page.Store.LoadAsync();

        await OpenAsync(page, first);

        Assert.That(KeysLeft(browser, page), Is.EqualTo(NoneLeft));
        Assert.That(page.Keys, Is.Not.Empty.And.All.Null);
    }

    /// <summary>
    /// At an address of none of the host's products there are accounts all the same: nothing of the admin is drawn, no
    /// call carries a key, and both are gone from the browser.
    /// </summary>
    [Test]
    public async Task WhereNoProductIs_NothingOfTheAdminIsDrawn_AndTheKeysGo()
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser);
        page.Instead = request => request.RequestUri!.AbsolutePath.StartsWith("/account/", StringComparison.Ordinal)
            ? AccountTestContext.Reply(HttpStatusCode.NotFound, """{"status":404,"detail":"NoProductHere"}""")
            : null;
        await page.Store.LoadAsync();

        await page.Menu.LoadAsync();
        await CallEverywhereAsync(page);

        Assert.Multiple(() =>
        {
            Assert.That((page.Access.AdminDoor, page.Menu.ShowsAdmin), Is.EqualTo((AdminDoor.NotThere, false)));
            Assert.That(KeysLeft(browser, page), Is.EqualTo(NoneLeft));
            Assert.That(page.Keys, Is.All.Null);
        });
    }

    /// <summary>The frame's question holds no page back: with no answer yet, the form is there to fill in.</summary>
    [Test]
    public void WhileTheAccountsDoNotAnswer_ThePageIsDrawnAllTheSame()
    {
        using var page = new TenantsHost(BrowserWithAKey());
        page.Use(new AccountApi(new HttpClient(new SilentHandler()) { BaseAddress = new Uri("http://localhost/") }));

        var cut = page.Open(typeof(ForgotPasswordPage));

        Assert.That(cut.FindAll("form"), Has.Count.EqualTo(1));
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

        Assert.That(KeysLeft(browser, page), Is.EqualTo(NoneLeft));
    }

    /// <summary>A visitor who kept no key is asked nothing more for it, on a landing page or by a call.</summary>
    [Test]
    public async Task WithNoKeyKept_NothingIsAskedForIt()
    {
        using var page = new TenantsHost();
        await page.Store.LoadAsync();

        page.Draw<ArrivalNotice>();
        page.Open(typeof(ForgotPasswordPage));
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

        Assert.That(KeysLeft(browser, page), Is.EqualTo(NoneLeft));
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
        Assert.That(KeysLeft(browser, page), Is.EqualTo(NoneLeft));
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
            Assert.That(KeysLeft(browser, page), Is.EqualTo(NoneLeft));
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

        Assert.That((KeysLeft(browser, page), told), Is.EqualTo((BothKept, 0)));
        Assert.That(page.Asked.Count(route => route == "account/providers"), Is.EqualTo(2));
    }

    /// <summary>
    /// Until there is an answer about the accounts, and after it, no call carries the kept key: not to the chat's
    /// routes, not to the admin's, not to open a chat and not to the accounts themselves.
    /// </summary>
    [Test]
    public async Task AKeptKey_IsSentNowhere()
    {
        var browser = BrowserWithAKey();
        using var page = new TenantsHost(browser) { Accounts = HttpStatusCode.InternalServerError };
        await page.Store.LoadAsync();

        await CallEverywhereAsync(page);
        string whileUnknown = KeysLeft(browser, page);
        page.Accounts = HttpStatusCode.OK;
        await CallEverywhereAsync(page);

        Assert.Multiple(() =>
        {
            Assert.That(whileUnknown, Is.EqualTo(BothKept), "they were still there to send");
            Assert.That(page.Asked, Does.Contain("v1/admin/overview").And.Contain("v1/sessions"));
            Assert.That(page.Keys, Is.All.Null);
        });
    }

    /// <summary>A guest opens the landing page and every page that asks for no sign-in.</summary>
    private static bool IsOpenedByAGuest(string first) => first == Landing ||
        Pages.Any(page => page.Name == first && !page.IsDefined(typeof(AuthorizeAttribute), inherit: true));

    /// <summary>Opens what is opened first: a page, the menu that every chat draws, or the admin's door.</summary>
    private static async Task OpenAsync(TenantsHost page, string first)
    {
        switch (first)
        {
            case Landing: page.Draw<ArrivalNotice>(); break;
            case ChatsMenu: await page.Menu.LoadAsync(); break;
            case AdminsDoor: await page.Access.ReadAdminDoorAsync(); break;
            case FirstCall: await page.Api.GetTextAsync("v1/model"); break;
            default: page.Open(Pages.Single(routed => routed.Name == first)); break;
        }
    }

    /// <summary>An API that never answers.</summary>
    private sealed class SilentHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => new TaskCompletionSource<HttpResponseMessage>().Task;
    }

    /// <summary>Calls the admin, the chat's routes and the opening of a chat, one after another.</summary>
    private static async Task CallEverywhereAsync(TenantsHost page)
    {
        await page.Api.GetTextAsync("v1/admin/overview");
        await page.Api.GetTextAsync("v1/model");
        await page.Api.CreateSessionAsync([]);
    }

    /// <summary>A browser that kept an admin key, and the chat's.</summary>
    private static TabStorage BrowserWithAKey() => new()
    {
        Kept = { [ChatStore.AdminKeyKey] = "admin-key", [ChatStore.ApiKeyKey] = "chat-key" }
    };

    /// <summary>The two keys this browser still keeps, then the two this page would send.</summary>
    private static string KeysLeft(TabStorage browser, TenantsHost page)
    {
        var (admins, chats) = (browser.Kept.GetValueOrDefault(ChatStore.AdminKeyKey),
            browser.Kept.GetValueOrDefault(ChatStore.ApiKeyKey));
        return $"{admins ?? "-"} {chats ?? "-"}, {page.Settings.AdminKey ?? "-"} {page.Settings.ApiKey ?? "-"}";
    }
}
