using System.Net;
using LouisAgent.Web.Accounts.Client.Tenants;

namespace LouisAgent.Web.Accounts.Tests.Access;

/// <summary>
/// The page a person lands on after a change says once where they are now: how it happened comes with the tab, and the
/// name from the API, never from the page before.
/// </summary>
public class ArrivalNoticeTests
{
    private readonly TabStorage _tab = new();

    [SetUp]
    public void Forget() => _tab.Kept.Clear();

    /// <summary>Ann's page, in the Jelly Lighthouse Lodge now.</summary>
    private TenantsHost Load() => new(_tab)
    {
        Me = TenantsHost.Person("ann", "Jelly Lighthouse Lodge"),
        Tenants = TenantsHost.Own("Jelly Lighthouse Lodge", "Wobbly Teapot House")
    };

    [TestCase(TenantChange.Switched, "You're now using Jelly Lighthouse Lodge.")]
    [TestCase(TenantChange.ByItself, "You're now using Jelly Lighthouse Lodge. What you had typed wasn't sent.")]
    public async Task ItSaysWhereTheyAre_Once(TenantChange change, string says)
    {
        using (var before = new TenantsHost(_tab)) await before.Note.LeaveAsync(change);

        using var page = Load();
        string? first = await page.Access.TakeArrivalNoticeAsync();
        using var reloaded = Load();
        string? second = await reloaded.Access.TakeArrivalNoticeAsync();

        Assert.That((first, second), Is.EqualTo((says, (string?)null)));
    }

    /// <summary>Without a change there is nothing to say, and nothing is asked of the API for it.</summary>
    [Test]
    public async Task WithNoChange_ItSaysNothing_AndAsksNothing()
    {
        using var page = Load();

        Assert.That(await page.Access.TakeArrivalNoticeAsync(), Is.Null);
        Assert.That(page.Asked, Is.Empty);
    }

    /// <summary>A name that can't be read leaves the notice out, never one without a name.</summary>
    [Test]
    public async Task WithoutAName_ItSaysNothing()
    {
        using var page = Load();
        await page.Note.LeaveAsync(TenantChange.Switched);
        page.Tenants = (HttpStatusCode.InternalServerError, "");

        Assert.That(await page.Access.TakeArrivalNoticeAsync(), Is.Null);
    }

    /// <summary>Losing one and picking the next is one change, and what counts is that it happened by itself.</summary>
    [Test]
    public async Task ThePickAfterALoss_KeepsThatItHappenedByItself()
    {
        using var page = Load();
        await page.Note.LeaveAsync(TenantChange.ByItself);
        await page.Note.LeaveAsync(TenantChange.Switched);

        Assert.That(await page.Note.ReadAsync(), Is.EqualTo(TenantChange.ByItself));
    }

    /// <summary>The tab keeps how it happened, nothing that names anybody, and a sign-out takes that away.</summary>
    [Test]
    public async Task TheTab_KeepsOnlyTheKind_AndNothingAfterASignOut()
    {
        using var page = Load();
        await page.Note.LeaveAsync(TenantChange.ByItself);
        string[] kept = [.. _tab.Kept.Values];

        await page.Menu.SignOutAsync();

        Assert.That(kept, Is.EqualTo(new[] { "by-itself" }));
        Assert.That(_tab.Kept, Is.Empty);
    }

    /// <summary>A tab whose storage is blocked costs only the notice.</summary>
    [Test]
    public async Task ABlockedStorage_CostsOnlyTheNotice()
    {
        using var page = new TenantsHost(new TabStorage(isBlocked: true));

        Assert.That(async () =>
        {
            await page.Note.LeaveAsync(TenantChange.Switched);
            await page.Note.ForgetAsync();
        }, Throws.Nothing);
        Assert.That(await page.Access.TakeArrivalNoticeAsync(), Is.Null);
    }
}
