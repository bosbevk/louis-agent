using System.Net;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Chat.Shell;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Components.Operators;

/// <summary>
/// Who is shown what on an admin page where there are accounts: the operator's sign-in to whoever still has a second
/// step to give, "not found" to everybody else, and the page only to the operator.
/// </summary>
public class OperatorSignInTests
{
    private const string Page = ".admin-layout .admin-page";

    [Test]
    public void AdminGate_AsksForTheSecondStep()
    {
        using var host = new OperatorHost();

        var cut = host.OpenAdmin();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".admin-layout h1").Select(title => title.TextContent),
                Is.EqualTo(new[] { "Operator sign-in" }));
            Assert.That(cut.FindAll(".admin-page"), Is.Empty);
            Assert.That(cut.FindAll("[data-part=admin-gate]"), Is.Empty);
            Assert.That(host.NotFound, Is.Zero);
        });
    }

    [Test]
    public void TheChatPage_StillOpens()
    {
        using var host = new OperatorHost { Me = TenantsHost.Person("bea", "own") };
        var services = host.Context.Services;
        services.AddSingleton(sp => new AgentApi(
            new HttpClient(host.Handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") },
            sp.GetRequiredService<ChatSettings>(), sp.GetRequiredService<IAccountAccess>()));
        services.AddSingleton(sp =>
            new CurrencyState(sp.GetRequiredService<AgentApi>(), host.Context.JSInterop.JSRuntime));
        services.AddSingleton(new ChatText());

        var cut = host.Context.Render<ChatShell>(parameters => parameters
            .Add(shell => shell.OpenSession, _ => Task.FromResult("sess_1"))
            .Add(shell => shell.VoicePrefix, "site/voice-")
            .Add(shell => shell.DefaultLanguage, "xx")
            .Add(shell => shell.Features, new ChatFeatures(Language: false)));

        cut.WaitForState(() => cut.FindAll("#composer-input").Count > 0);
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-part=admin-gate]"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Operator sign-in"));
        });
    }

    /// <summary>
    /// At a customers' address the API tells nobody they are the operator, so the page isn't there for anyone, and a
    /// person signed out is told the same at the operator's own.
    /// </summary>
    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.Unauthorized)]
    public void AtACustomersAddress_ThePageIsNotThere(HttpStatusCode signedIn)
    {
        using var host = new OperatorHost
        {
            Me = signedIn == HttpStatusCode.OK ? TenantsHost.Person("ann", "own") : (signedIn, "")
        };

        var cut = host.OpenAdmin();

        Assert.Multiple(() =>
        {
            Assert.That(host.NotFound, Is.EqualTo(1));
            Assert.That(cut.Markup.Trim(), Is.Empty);
        });
    }

    [Test]
    public void TheOperator_SeesThePage()
    {
        using var host = new OperatorHost { Me = OperatorHost.Ready };

        var cut = host.OpenAdmin();

        Assert.That(cut.FindAll(Page), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task BeforeTheApiAnswers_NothingOfTheAdminIsDrawn()
    {
        using var host = new OperatorHost();
        var held = new HeldHandler();
        host.Context.Services.AddSingleton(new AccountApi(
            new HttpClient(held) { BaseAddress = new Uri("http://localhost/") }));

        var cut = host.OpenAdmin();

        Assert.That(cut.Markup.Trim(), Is.Empty);
        await cut.InvokeAsync(() => held.Answer.SetResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        cut.WaitForState(() => cut.FindAll(Page).Count == 1);
        Assert.That(host.NotFound, Is.Zero);
    }

    [Test]
    public void WhenTheApiFailsToAnswer_AQuietLineOffersToTryAgain_WithNoWordOfAnAdmin()
    {
        using var host = new OperatorHost { Providers = (HttpStatusCode.InternalServerError, "") };

        var cut = host.OpenAdmin();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".hint .muted").Select(line => line.TextContent),
                Is.EqualTo(new[] { "This page couldn't be loaded." }));
            Assert.That(cut.FindAll("button").Select(button => button.TextContent.Trim()),
                Is.EqualTo(new[] { "Try again" }));
            Assert.That(cut.Markup, Does.Not.Contain("admin").IgnoreCase.And.Not.Contain("operator").IgnoreCase);
            Assert.That(cut.FindAll("h1, [role=alert], .admin-layout"), Is.Empty);
            Assert.That(host.NotFound, Is.Zero);
        });
    }

    [Test]
    public async Task TryAgain_ReadsAnew_AndOpensThePage()
    {
        using var host = new OperatorHost
        {
            Me = OperatorHost.Ready,
            Providers = (HttpStatusCode.InternalServerError, "")
        };
        var cut = host.OpenAdmin();
        host.Providers = (HttpStatusCode.OK, """{"providers":[]}""");

        await cut.Find("button").ClickAsync();

        Assert.That(cut.FindAll(Page), Has.Count.EqualTo(1));
    }

    [TestCase(true, TestName = "AfterTryAgain_TheAdminPagesHeadingGetsTheFocus")]
    [TestCase(false, TestName = "AfterTryAgain_TheSignInsHeadingGetsTheFocus")]
    public async Task AfterTryAgain_TheHeadingGetsTheFocus(bool isReady)
    {
        using var host = new OperatorHost
        {
            Me = isReady ? OperatorHost.Ready : OperatorHost.Waiting,
            Providers = (HttpStatusCode.InternalServerError, "")
        };
        var dialogs = host.Context.JSInterop.SetupModule(FrameworkScripts.Dialogs);
        var cut = host.OpenAdmin();

        await cut.Find("button").ClickAsync();
        Assert.That(dialogs.Invocations, Is.Empty, "with still no answer, the focus stays on the button");

        host.Providers = (HttpStatusCode.OK, """{"providers":[]}""");
        await cut.Find("button").ClickAsync();

        Assert.That(dialogs.Invocations.Select(call => call.Identifier), Is.EqualTo(new[] { "focusHeading" }));
    }

    [Test]
    public async Task AfterTheSignIn_ThePagesHeadingGetsTheFocus()
    {
        using var host = new OperatorHost { After = OperatorHost.Ready };
        var dialogs = host.Context.JSInterop.SetupModule(FrameworkScripts.Dialogs);
        var cut = host.OpenAdmin();
        cut.Find("input[type=password]").Input("Pass!1word");
        cut.Find("input[autocomplete=one-time-code]").Change("123456");

        await cut.Find("form").SubmitAsync();

        cut.WaitForState(() => cut.FindAll(Page).Count == 1);
        Assert.That(dialogs.Invocations.Select(call => call.Identifier), Is.EqualTo(new[] { "focusHeading" }));
    }

    [Test]
    public void APageThatOpensAtOnce_LeavesTheFocusWhereItIs()
    {
        using var host = new OperatorHost { Me = OperatorHost.Ready };
        var dialogs = host.Context.JSInterop.SetupModule(FrameworkScripts.Dialogs);

        host.OpenAdmin();

        Assert.That(dialogs.Invocations, Is.Empty);
    }

    [Test]
    public async Task ASecondStepThatGrowsOld_IsAskedForAgain_InThePagesPlace()
    {
        using var host = new OperatorHost { Me = OperatorHost.Ready };
        var cut = host.OpenAdmin();
        host.Me = OperatorHost.Waiting;

        await cut.InvokeAsync(() => host.Context.Services.GetRequiredService<IAccountAccess>()
            .ReadAdminDoorAnewAsync());

        cut.WaitForState(() => cut.FindAll(".admin-page").Count == 0);
        Assert.That(cut.FindAll(".admin-layout h1").Select(title => title.TextContent),
            Is.EqualTo(new[] { "Operator sign-in" }));
    }

    /// <summary>An API that answers when a test says so.</summary>
    private sealed class HeldHandler : HttpMessageHandler
    {
        public TaskCompletionSource<HttpResponseMessage> Answer { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => Answer.Task;
    }
}
