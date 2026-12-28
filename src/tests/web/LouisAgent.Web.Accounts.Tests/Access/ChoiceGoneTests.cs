using System.Net;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Access;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Tests.Components;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Areas;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Accounts.Tests.Access;

/// <summary>
/// After a call that wasn't found, the person's own answer says whether their home or company is gone: signed in with
/// none chosen they are taken to choose, once and loaded fresh, and in every other case they stay where they are.
/// </summary>
public class ChoiceGoneTests
{
    [Test]
    public async Task WithNoneChosenAnyMore_TheyGoToChoose_Once()
    {
        using var page = new TenantsHost { Me = TenantsHost.Person("ann", "wobbly") };
        await page.State.LoadAsync();
        page.Me = TenantsHost.Person("ann", null);

        bool[] left = await Task.WhenAll(page.Access.LeaveIfChoiceIsGoneAsync(wasSending: false),
            page.Access.LeaveIfChoiceIsGoneAsync(wasSending: true));
        bool again = await page.Access.LeaveIfChoiceIsGoneAsync(wasSending: true);

        Assert.Multiple(() =>
        {
            Assert.That(left, Is.All.True);
            Assert.That(again, Is.True);
            Assert.That(page.Access.IsChoiceGone, Is.True);
            Assert.That(page.Went, Is.EqualTo(new[] { ("choose", true) }));
        });
    }

    /// <summary>
    /// Still in one, or not signed in: the 404 is about something else. An answer that didn't come says nothing.
    /// </summary>
    [TestCaseSource(nameof(NotGone))]
    public async Task InEveryOtherCase_TheyStay((HttpStatusCode, string) me)
    {
        using var page = new TenantsHost { Me = me };

        bool isLeaving = await page.Access.LeaveIfChoiceIsGoneAsync(wasSending: true);

        Assert.Multiple(() =>
        {
            Assert.That(isLeaving, Is.False);
            Assert.That(page.Access.IsChoiceGone, Is.False);
            Assert.That(page.Went, Is.Empty);
        });
    }

    private static IEnumerable<TestCaseData> NotGone()
    {
        yield return new TestCaseData(TenantsHost.Person("ann", "wobbly")).SetArgDisplayNames("still in one");
        yield return new TestCaseData((HttpStatusCode.Unauthorized, "")).SetArgDisplayNames("not signed in");
        yield return new TestCaseData((HttpStatusCode.InternalServerError, "")).SetArgDisplayNames("no answer");
        yield return new TestCaseData((HttpStatusCode.OK, "<html>")).SetArgDisplayNames("not to be read");
    }

    /// <summary>An API without accounts says so once, and isn't asked again however many calls aren't found.</summary>
    [Test]
    public async Task AnApiWithoutAccounts_IsAskedOnce()
    {
        using var page = new TenantsHost { Accounts = HttpStatusCode.NotFound };

        await page.Access.LeaveIfChoiceIsGoneAsync(wasSending: true);
        await page.Access.LeaveIfChoiceIsGoneAsync(wasSending: true);

        Assert.That(page.Asked, Is.EqualTo(new[] { "account/providers" }));
    }

    /// <summary>
    /// The next page hears that it happened by itself when they were in one or were sending something, and hears
    /// nothing when they came with none chosen.
    /// </summary>
    [TestCase("wobbly", false, TenantChange.ByItself)]
    [TestCase(null, true, TenantChange.ByItself)]
    [TestCase(null, false, null)]
    public async Task TheNextPage_HearsItHappenedByItself_WhenSomethingWasLost(string? before, bool wasSending,
        TenantChange? said)
    {
        using var page = new TenantsHost { Me = TenantsHost.Person("ann", before) };
        await page.State.LoadAsync();
        page.Me = TenantsHost.Person("ann", null);

        await page.Access.LeaveIfChoiceIsGoneAsync(wasSending);

        Assert.That(await page.Note.ReadAsync(), Is.EqualTo(said));
    }

    /// <summary>
    /// On a site that names the accounts, the client that calls the agent asks them: the refused words go once, and the
    /// page goes to choose.
    /// </summary>
    [Test]
    public async Task ASiteThatNamesTheAccounts_HasItsCallsAskThem()
    {
        var api = new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/account/providers" => Json("""{"providers":[]}"""),
            "/account/me" => Json(TenantsHost.Person("ann", null).Item2),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });
        await using var ctx = new BunitContext();
        ctx.Services.AddScoped(_ => new HttpClient(api) { BaseAddress = new Uri("http://localhost/") });
        ctx.Services.AddSingleton<IJSRuntime>(new TabStorage());
        ctx.Services.AddSiteAreas(areas => areas.Accounts(typeof(ChoiceGoneTests)));
        var agent = ctx.Services.GetRequiredService<AgentApi>();

        var refused = Assert.ThrowsAsync<AgentApiException>(() => agent.PostAsync("v1/sessions/s/messages", "words"));
        Assert.ThrowsAsync<AgentApiException>(() => agent.PostAsync("v1/sessions/s/messages", "words"));

        Assert.Multiple(() =>
        {
            Assert.That(ctx.Services.GetRequiredService<IAccountAccess>(), Is.InstanceOf<AccountAccess>());
            Assert.That(refused!.IsChoiceGone, Is.True);
            Assert.That(api.Requests.Count(request => request.Method == HttpMethod.Post), Is.EqualTo(1));
        });
    }

    private static HttpResponseMessage Json(string body) => AccountTestContext.Reply(HttpStatusCode.OK, body);
}
