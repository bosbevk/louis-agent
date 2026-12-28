using System.Net;
using System.Text;
using LouisAgent.Web.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Testing.Sites;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Access;

/// <summary>
/// A call that isn't found is asked about once: when the person's home or company is no longer theirs, that call isn't
/// sent again and no other leaves the page, and any other 404 stays what it is.
/// </summary>
public class ChoiceGoneCallsTests
{
    /// <summary>The client over an API that answers every call with this status, and what was asked of it.</summary>
    private static (AgentApi Api, StubHandler Handler) Client(HttpStatusCode status, IAccountAccess? access)
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent("""{"type":"error","error":{"type":"not_found_error","message":"Gone."}}""",
                Encoding.UTF8, "application/json")
        });
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        return (new AgentApi(http, new ChatSettings(), access), handler);
    }

    [Test]
    public void OnceTheChoiceIsGone_ThatCallSaysSo_AndNoOtherIsSent()
    {
        var (api, handler) = Client(HttpStatusCode.NotFound, new ScriptedAccess(isGone: true));

        var first = Assert.ThrowsAsync<AgentApiException>(() => api.CreateSessionAsync([]));
        var second = Assert.ThrowsAsync<AgentApiException>(() => api.CreateSessionAsync([]));

        Assert.Multiple(() =>
        {
            Assert.That(first!.IsChoiceGone, Is.True);
            Assert.That(second!.IsChoiceGone, Is.True);
            Assert.That(api.IsChoiceGone, Is.True);
            Assert.That(handler.Requests, Has.Count.EqualTo(1));
        });
    }

    /// <summary>A chat the server let go is a 404 too, and the page goes on as it did.</summary>
    [Test]
    public void A404ThatIsAboutAChat_StaysWhatItIs()
    {
        var access = new ScriptedAccess(isGone: false);
        var (api, handler) = Client(HttpStatusCode.NotFound, access);

        var first = Assert.ThrowsAsync<AgentApiException>(() => api.CancelAsync("sess_old"));
        Assert.ThrowsAsync<AgentApiException>(() => api.CancelAsync("sess_old"));

        Assert.Multiple(() =>
        {
            Assert.That(access.Asked, Has.Count.EqualTo(2));
            Assert.That(first!.IsChoiceGone, Is.False);
            Assert.That(first.Message, Is.EqualTo("Gone."));
            Assert.That(handler.Requests, Has.Count.EqualTo(2));
        });
    }

    /// <summary>
    /// Accounts hear whether the call carried words of the person's, so the next page can say those weren't sent.
    /// </summary>
    [Test]
    public void WhetherTheCallCarriedSomething_IsSaid()
    {
        var access = new ScriptedAccess(isGone: false);
        var (api, _) = Client(HttpStatusCode.NotFound, access);

        Assert.ThrowsAsync<AgentApiException>(() => api.GetTextAsync("v1/model"));
        Assert.ThrowsAsync<AgentApiException>(() => api.PostAsync("v1/sessions/s/messages", "words"));

        Assert.That(access.Asked, Is.EqualTo(new[] { false, true }));
    }

    /// <summary>Only a call that isn't found can be about the choice, and an admin's route never is.</summary>
    [TestCase(HttpStatusCode.NotFound, "v1/admin/overview")]
    [TestCase(HttpStatusCode.Unauthorized, "v1/model")]
    [TestCase(HttpStatusCode.InternalServerError, "v1/model")]
    public void AnyOtherRefusal_AsksNothing(HttpStatusCode status, string address)
    {
        var access = new ScriptedAccess(isGone: true);
        var (api, _) = Client(status, access);

        var refused = Assert.ThrowsAsync<AgentApiException>(() => api.GetTextAsync(address));

        Assert.That(access.Asked, Is.Empty);
        Assert.That(refused!.IsChoiceGone, Is.False);
    }

    /// <summary>
    /// A site that names no accounts still gives its views the answers, and may show everything the host shows.
    /// </summary>
    [Test]
    public async Task ASiteWithoutAccounts_ShowsWhatTheHostShows()
    {
        await using var site = SiteServices.BuildForWebsite(areas => areas.Chat());
        using var view = site.CreateScope();

        var access = view.ServiceProvider.GetService<IAccountAccess>();

        Assert.That(access, Is.SameAs(NoAccountAccess.Instance));
        Assert.That(await access!.MaySeeHostAsync(), Is.True);
    }
}
