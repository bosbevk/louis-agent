using System.Net;

namespace LouisAgent.Web.Accounts.Tests.Access;

/// <summary>
/// What belongs to the host itself, its git, its files and its models' profiles, shows to its operator alone where
/// there are accounts, and to everybody where there are none, as before.
/// </summary>
public class MaySeeHostTests
{
    [TestCaseSource(nameof(People))]
    public async Task OnlyTheOperator_MaySeeIt((HttpStatusCode, string) me, bool may)
    {
        using var page = new TenantsHost { Me = me };

        Assert.That(await page.Access.MaySeeHostAsync(), Is.EqualTo(may));
    }

    private static IEnumerable<TestCaseData> People()
    {
        yield return Case("the operator", TenantsHost.Person("ann", "own", "ready"), may: true);
        yield return Case("the operator, in no tenant", TenantsHost.Person("ann", null, "ready"), may: true);
        yield return Case("no second step yet", TenantsHost.Person("ann", "own", "second-step-needed"), may: false);
        yield return Case("a member", TenantsHost.Person("ann", "own"), may: false);
        yield return Case("nobody", (HttpStatusCode.Unauthorized, ""), may: false);
        yield return Case("no answer", (HttpStatusCode.InternalServerError, ""), may: false);

        static TestCaseData Case(string who, (HttpStatusCode, string) me, bool may) =>
            new TestCaseData(me, may).SetArgDisplayNames(who);
    }

    [Test]
    public async Task WhereTheApiHasNoAccounts_EverybodyMay()
    {
        using var page = new TenantsHost { Accounts = HttpStatusCode.NotFound };

        Assert.That(await page.Access.MaySeeHostAsync(), Is.True);
    }

    /// <summary>An API in trouble hasn't said that it has no accounts, so nothing shows until it answers.</summary>
    [Test]
    public async Task AnApiThatFails_HidesIt_AndIsAskedAgainLater()
    {
        using var page = new TenantsHost
        {
            Me = TenantsHost.Person("ann", "own", "ready"),
            Accounts = HttpStatusCode.InternalServerError
        };
        bool whileFailing = await page.Access.MaySeeHostAsync();

        page.Accounts = HttpStatusCode.OK;

        Assert.That((whileFailing, await page.Access.MaySeeHostAsync()), Is.EqualTo((false, true)));
    }

    /// <summary>Several views ask as a page draws,and who is signed in is read once for them all.</summary>
    [Test]
    public async Task ASecondView_AsksTheApiNothingMore()
    {
        using var page = new TenantsHost { Me = TenantsHost.Person("ann", "own") };

        await page.Access.MaySeeHostAsync();
        await page.Access.MaySeeHostAsync();

        Assert.That(page.Asked, Is.EqualTo(new[] { "account/providers", "account/me" }));
    }

    /// <summary>Whoever signed in on this page is weighed anew, without a load between.</summary>
    [Test]
    public async Task WhenSomebodyElseSignsIn_TheAnswerIsTheirs()
    {
        using var page = new TenantsHost { Me = TenantsHost.Person("ann", "own", "ready") };
        bool annMay = await page.Access.MaySeeHostAsync();

        page.Me = TenantsHost.Person("ben", "own");
        await page.State.LoadAsync();

        Assert.That((annMay, await page.Access.MaySeeHostAsync()), Is.EqualTo((true, false)));
    }
}
