using System.Net;
using LouisAgent.Web.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Components.Chat.Shell;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Testing;
using LouisAgent.Web.Testing.Styles.Sheets;
using LouisAgent.Web.Tests.Access;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Components.Chat.Shell;

/// <summary>
/// After somebody's home or company changes, the chat says once where they are now, above the messages, until they
/// close it, send something or go to another chat. What was refused there is nowhere on the page.
/// </summary>
public class ChatArrivalTests
{
    private const string Arrival = "You're now using Jelly Lighthouse Lodge. What you had typed wasn't sent.";

    private const string Refused = "The key is under the blue pot";

    [Test]
    public void TheNotice_StandsAboveTheMessages_AndTakesTheFocus()
    {
        var access = new ScriptedAccess(isGone: false, Arrival);
        using var ctx = Context(access);

        var cut = Render(ctx);

        var notice = cut.Find(".notice");
        Assert.Multiple(() =>
        {
            var words = notice.QuerySelector("span");
            Assert.That(words?.TextContent, Is.EqualTo(Arrival));
            Assert.That(notice.GetAttribute("role"), Is.EqualTo("group"));
            Assert.That(notice.GetAttribute("tabindex"), Is.EqualTo("-1"));
            Assert.That(notice.GetAttribute("aria-labelledby"), Is.Not.Null.And.EqualTo(words?.Id));
            Assert.That(notice.QuerySelector("button")?.GetAttribute("aria-label"), Is.EqualTo("Close"));
            Assert.That(cut.Markup.IndexOf("class=\"notice", StringComparison.Ordinal),
                Is.LessThan(cut.Markup.IndexOf("class=\"messages", StringComparison.Ordinal)));
            ctx.JSInterop.VerifyFocusAsyncInvoke();
            Assert.That(access.ArrivalsTaken, Is.EqualTo(1));
        });
    }

    [Test]
    public void WithNothingToSay_ItAsksOnce_AndShowsNoNotice()
    {
        var access = new ScriptedAccess(isGone: false);
        using var ctx = Context(access);
        var cut = Render(ctx);

        cut.Render(parameters => parameters.Add(shell => shell.Title, "Again"));

        Assert.Multiple(() =>
        {
            Assert.That(access.ArrivalsTaken, Is.EqualTo(1));
            Assert.That(cut.FindAll(".notice"), Is.Empty);
        });
    }

    [Test]
    public async Task ClosingIt_PutsTheFocusInTheMessageBox()
    {
        using var ctx = Context(new ScriptedAccess(isGone: false, Arrival));
        var cut = Render(ctx);

        await cut.Find(".notice button").ClickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".notice"), Is.Empty);
            Assert.That(ctx.JSInterop.Invocations.Where(call => call.Identifier == "focusEnd")
                .Select(call => call.Arguments[0]), Is.EqualTo(new[] { "#composer-input" }));
        });
    }

    [Test]
    public void SendingSomething_TakesItAway()
    {
        using var ctx = Context(new ScriptedAccess(isGone: false, Arrival));
        var cut = Render(ctx);
        cut.WaitForElement(".notice");

        Send(cut, SessionStreamFixture.Question);

        Assert.That(cut.FindAll(".notice"), Is.Empty);
    }

    [Test]
    public async Task GoingToAnotherChat_TakesItAway()
    {
        using var ctx = Context(new ScriptedAccess(isGone: false, Arrival));
        var store = ctx.Services.GetRequiredService<ChatStore>();
        await store.LoadAsync();
        store.Chats.Add(new LouisAgent.Web.Chats.Chat { SessionId = "sess_other" });
        var cut = Render(ctx);
        cut.WaitForElement(".notice");

        cut.Render(parameters => parameters.Add(shell => shell.SessionId, "sess_other"));

        Assert.That(cut.FindAll(".notice"), Is.Empty);
    }

    /// <summary>
    /// Words refused for a home they no longer have are on neither the page that sent them nor the one loaded after.
    /// </summary>
    [Test]
    public void AfterTheFreshLoad_TheRefusedWords_AreNowhereOnThePage()
    {
        var browser = new KeptChats();
        using (var first = Context(new ScriptedAccess(isGone: true), browser, refusesMessages: true))
        {
            Send(Render(first), Refused);
        }

        using var next = Context(new ScriptedAccess(isGone: false, Arrival), browser);
        var cut = Render(next);
        cut.WaitForElement(".notice");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Not.Contain(Refused));
            Assert.That(cut.Find("#composer-input").GetAttribute("value"), Is.Null.Or.Empty);
            Assert.That(browser.Chats, Does.Not.Contain(Refused));
        });
    }

    /// <summary>
    /// Below <c>lg</c> the panel's tab floats at the column's corner, so the notice starts under it and its close
    /// button is never covered; from <c>lg</c> there is no tab, and it keeps its small gap.
    /// </summary>
    [Test]
    public void BelowLg_ItStartsUnderThePanelsTab()
    {
        using var ctx = Context(new ScriptedAccess(isGone: false, Arrival));

        var cut = Render(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".notice").ClassList,
                Does.Contain("arrival-notice").And.Contain("mt-lg-2").And.No.Member("mt-2"));
            Assert.That(FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/chat/_conversation.scss"),
                Does.Contain(".work-tab-open ~ .arrival-notice { margin-top: 58px; }"));
        });
    }

    private static void Send(IRenderedComponent<ChatShell> cut, string words)
    {
        cut.WaitForState(() => cut.FindAll("#composer-input").Count > 0);
        cut.Find("#composer-input").Input(words);
        cut.Find("#send-button").Click();
        cut.WaitForState(() => cut.FindAll("button.stop").Count == 0, TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// The shell over an API that answers, or that finds no chat to write in, and over this browser's chats where a
    /// test keeps them across two loads.
    /// </summary>
    private static BunitContext Context(ScriptedAccess access, IJSRuntime? browser = null, bool refusesMessages = false)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var handler = new StubHandler(request =>
            refusesMessages && request.RequestUri!.AbsolutePath.EndsWith("/messages", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : FixtureApi.Answer(request));
        var api = new AgentApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }, settings,
            access);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(new ChatStore(browser ?? ctx.JSInterop.JSRuntime, settings));
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        ctx.Services.AddSingleton<IAccountAccess>(access);
        return ctx;
    }

    private static IRenderedComponent<ChatShell> Render(BunitContext ctx)
    {
        var api = ctx.Services.GetRequiredService<AgentApi>();
        return ctx.Render<ChatShell>(parameters => parameters
            .Add(shell => shell.OpenSession, _ => api.CreateSessionAsync([]))
            .Add(shell => shell.VoicePrefix, "site/voice-")
            .Add(shell => shell.DefaultLanguage, "xx"));
    }

    /// <summary>The chats a browser keeps over two loads of a page.</summary>
    private sealed class KeptChats : IJSRuntime
    {
        public string Chats { get; private set; } = "[]";

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            bool isChats = args is ["louis-agent.chats", ..];
            if (isChats && args is [_, string written]) Chats = written;
            object? read = isChats && args!.Length == 1 ? Chats : null;
            return ValueTask.FromResult((TValue)read!);
        }

        /// <summary>The store never sets a limit on a call of its own.</summary>
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => throw new NotSupportedException();
    }
}
