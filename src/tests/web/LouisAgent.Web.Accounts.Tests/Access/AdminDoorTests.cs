using System.Net;
using LouisAgent.Web.Access;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Accounts.Tests.Access;

/// <summary>
/// What stands between a person and the admin, and whether the menu shows the way there: only what the API says of
/// whoever is signed in opens anything, and until it has said so nothing of the admin is drawn.
/// </summary>
public class AdminDoorTests
{
    private static readonly (HttpStatusCode, string) NoAnswer = (HttpStatusCode.ServiceUnavailable, "");

    [TestCaseSource(nameof(People))]
    public async Task WhoeverIsSignedIn_SaysWhatStandsThere((HttpStatusCode, string) me, AdminDoor door, bool shows)
    {
        using var page = new TenantsHost { Me = me };
        var before = (page.Access.AdminDoor, page.Menu.ShowsAdmin);

        await page.Menu.LoadAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(before, Is.EqualTo((AdminDoor.NotKnown, false)), "nothing before the first read");
            Assert.That(await page.Access.ReadAdminDoorAsync(), Is.EqualTo(door));
            Assert.That((page.Access.AdminDoor, page.Menu.ShowsAdmin), Is.EqualTo((door, shows)));
        });
    }

    private static IEnumerable<TestCaseData> People()
    {
        yield return Case("the operator", TenantsHost.Person("ann", "own", "ready"), AdminDoor.Open, true);
        yield return Case("no second step yet", TenantsHost.Person("ann", "own", "second-step-needed"),
            AdminDoor.SecondStep, true);
        yield return Case("a member", TenantsHost.Person("ann", "own"), AdminDoor.NotThere, false);
        yield return Case("nobody", (HttpStatusCode.Unauthorized, ""), AdminDoor.NotThere, false);
        yield return Case("no answer", NoAnswer, AdminDoor.NotKnown, false);

        static TestCaseData Case(string who, (HttpStatusCode, string) me, AdminDoor door, bool shows) =>
            new TestCaseData(me, door, shows).SetArgDisplayNames(who);
    }

    /// <summary>
    /// Only an API that says it has no accounts leaves the admin to its key; one that fails to answer says nothing.
    /// </summary>
    [TestCase(HttpStatusCode.NotFound, AdminDoor.Key, true)]
    [TestCase(HttpStatusCode.InternalServerError, AdminDoor.NotKnown, false)]
    [TestCase(HttpStatusCode.ServiceUnavailable, AdminDoor.NotKnown, false)]
    public async Task WhereNobodyCanBeSignedIn_OnlyAnAnswerLeavesTheKey(HttpStatusCode accounts, AdminDoor door,
        bool shows)
    {
        using var page = new TenantsHost { Accounts = accounts };

        Assert.That(await page.Access.ReadAdminDoorAsync(), Is.EqualTo(door));
        Assert.That(page.Menu.ShowsAdmin, Is.EqualTo(shows));
    }

    /// <summary>
    /// A second step that grew too old while the page was open is asked for again, and an answer that doesn't come
    /// closes the admin until one does.
    /// </summary>
    [Test]
    public async Task AnOpenAdmin_FollowsWhatTheApiSaysNow()
    {
        using var page = new TenantsHost { Me = TenantsHost.Person("ann", "own", "ready") };
        await page.Access.ReadAdminDoorAsync();
        var seen = new List<(AdminDoor, bool)>();
        page.Access.AdminDoorChanged += () => seen.Add((page.Access.AdminDoor, page.Menu.ShowsAdmin));

        page.Me = TenantsHost.Person("ann", "own", "second-step-needed");
        await page.Access.ReadAdminDoorAnewAsync();
        page.Me = NoAnswer;
        await page.Access.ReadAdminDoorAnewAsync();
        page.Me = TenantsHost.Person("ann", "own", "ready");
        await page.Access.ReadAdminDoorAsync();
        page.State.Clear();

        Assert.That(seen, Is.EqualTo(new[]
        {
            (AdminDoor.SecondStep, true), (AdminDoor.NotKnown, false), (AdminDoor.Open, true),
            (AdminDoor.NotThere, false)
        }));
    }

    /// <summary>
    /// A key this browser kept from before is taken out of it once there are known to be accounts, and else left.
    /// </summary>
    [TestCase(HttpStatusCode.OK, false)]
    [TestCase(HttpStatusCode.NotFound, true)]
    [TestCase(HttpStatusCode.InternalServerError, true)]
    public async Task AKeptAdminKey_StaysOnlyWhereThereAreNoAccounts(HttpStatusCode accounts, bool stays)
    {
        var browser = new TabStorage { Kept = { [ChatStore.AdminKeyKey] = "kept-key" } };
        using var page = new TenantsHost(browser) { Accounts = accounts };

        await page.Access.ReadAdminDoorAsync();

        Assert.That(browser.Kept.ContainsKey(ChatStore.AdminKeyKey), Is.EqualTo(stays));
    }

    /// <summary>An admin page's parts ask together as it opens, and who is signed in is read once for all.</summary>
    [Test]
    public async Task PartsThatAskTogether_ShareOneRead()
    {
        using var page = new TenantsHost { Me = TenantsHost.Person("ann", "own", "ready") };

        await Task.WhenAll(page.Access.ReadAdminDoorAsync(), page.Access.ReadAdminDoorAsync());
        await page.Access.ReadAdminDoorAsync();

        Assert.That(page.Asked, Is.EqualTo(new[] { "account/providers", "account/me" }));
    }
}
