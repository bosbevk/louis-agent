using System.Net;
using System.Text;
using LouisAgent.CodeReview.Pages;
using LouisAgent.Web.Access;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Chat.Shell;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.CodeReview.Tests.Pages;

/// <summary>
/// The sidebar's links to the host's own files and git are for who may see them: on a site with accounts its operator,
/// and nobody before that is known.
/// </summary>
public class HostLinksTests
{
    private const string Member = """{"userId":"1","tenantId":"home","email":"ann@x.test","displayName":"Ann","emailConfirmed":true,"logins":[],"hasPassword":true}""";

    private const string Operator = """{"userId":"1","tenantId":"home","email":"ann@x.test","displayName":"Ann","emailConfirmed":true,"logins":[],"hasPassword":true,"operator":"ready"}""";

    [Test]
    public void UntilTheAnswerIsYes_ThereIsNoLink_NorAnEmptyListOfThem()
    {
        var access = new HeldAccess();
        using var ctx = Context();
        ctx.Services.AddSingleton<IAccountAccess>(access);
        Answering(ctx, _ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var cut = Render(ctx);
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".sidebar a.side-link"), Is.Empty);
            Assert.That(cut.FindAll(".sidebar .side-nav"), Is.Empty);
        });

        cut.InvokeAsync(() => access.Answer.SetResult(true));
        cut.WaitForState(() => cut.FindAll(".sidebar a.side-link").Count == 3, TimeSpan.FromSeconds(10));
    }

    [TestCase(Member, HttpStatusCode.OK, 0, TestName = "AMember_GetsNoLinkToTheHostsScreens")]
    [TestCase("", HttpStatusCode.InternalServerError, 0, TestName = "WhenWhoTheyAreCannotBeRead_ThereAreNoLinks")]
    // Files, Changes and Branches, and the framework's own link to the admin at the sidebar's foot.
    [TestCase(Operator, HttpStatusCode.OK, 4, TestName = "TheOperator_GetsTheLinks")]
    public void BehindAccounts_TheLinksFollowWhoTheyAre(string me, HttpStatusCode status, int links)
    {
        using var ctx = Context();
        Answering(ctx, request => AccountAnswer(request, me, status));

        var cut = Render(ctx);

        Assert.That(cut.FindAll(".sidebar a.side-link[href^=admin]"), Has.Count.EqualTo(links));
    }

    /// <summary>The API the accounts ask, which the app's own program registers.</summary>
    private static void Answering(BunitContext ctx, Func<HttpRequestMessage, HttpResponseMessage> answer) =>
        ctx.Services.AddSingleton(new HttpClient(new StubHandler(answer))
        {
            BaseAddress = new Uri("http://localhost/")
        });

    /// <summary>
    /// What a host with accounts answers: that it has them, who is signed in as given, and no list of anything else.
    /// </summary>
    private static HttpResponseMessage AccountAnswer(HttpRequestMessage request, string me, HttpStatusCode status)
    {
        string path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/providers", StringComparison.Ordinal))
            return Json(HttpStatusCode.OK, """{"providers":[]}""");
        return path.EndsWith("/me", StringComparison.Ordinal)
            ? Json(status, me)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var api = FixtureApi.Client(settings);
        ctx.Services.AddScoped(_ => settings);
        ctx.Services.AddScoped(_ => new ChatStore(ctx.JSInterop.JSRuntime, settings));
        ctx.Services.AddScoped(_ => api);
        ctx.Services.AddScoped(_ => new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        ctx.Services.AddScoped(_ => new ChatHandoff("chat"));
        ctx.Services.AddSiteAreas(CodeReviewAreas.Name);
        return ctx;
    }

    private static IRenderedComponent<ChatPage> Render(BunitContext ctx)
    {
        var cut = ctx.Render<ChatPage>();
        cut.WaitForState(() => cut.FindAll("#composer-input").Count > 0, TimeSpan.FromSeconds(10));
        return cut;
    }

    /// <summary>Whether the person may see what is the host's, answered when a test says.</summary>
    private sealed class HeldAccess : IAccountAccess
    {
        public TaskCompletionSource<bool> Answer { get; } = new();

        public bool IsChoiceGone => false;

        public Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending) => Task.FromResult(false);

        public Task<bool> MaySeeHostAsync() => Answer.Task;

        public AdminDoor AdminDoor => AdminDoor.NotKnown;

        public event Action? AdminDoorChanged
        {
            add { }
            remove { }
        }

        public Task<AdminDoor> ReadAdminDoorAsync() => Task.FromResult(AdminDoor);

        public Task ReadAdminDoorAnewAsync() => Task.CompletedTask;

        public Task<string?> TakeArrivalNoticeAsync() => Task.FromResult<string?>(null);
    }
}
