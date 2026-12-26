using System.Text.Json;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Tests.Chats.Playing;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Tests.Controls.Widget.Door.Full;

/// <summary>
/// A visitor's chat takes the host's number of messages. Past it the guide says so in the API's words, with a button
/// that starts a new chat, and a refused message is never lost: its words go back into the box.
/// </summary>
public class FullChatTests
{
    /// <summary>Where the widget keeps its talks in the browser.</summary>
    private const string ChatsKey = "louis-agent.widget-chats";

    /// <summary>The saved talk's session, which the stub API holds to be full.</summary>
    private const string FullSession = "sess_full";

    /// <summary>The button that leaves a full chat.</summary>
    private const string StartNewChat = "[data-part=start-new-chat]";

    /// <summary>The visitor's words the API refuses.</summary>
    private const string Refused = "And what does it cost?";

    /// <summary>The page the visitor reads, as the widget's module hands it over.</summary>
    private const string PagesText = "The words of the page.";

    /// <summary>How long a draw may take before a test gives up on it.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>
    /// A context whose browser holds the talk given, over an API that answers a message as <paramref name="answer"/>
    /// says, else as the fixture does.
    /// </summary>
    private static BunitContext Context(string? saved, Func<HttpRequestMessage, HttpResponseMessage?> answer,
        out StubHandler handler)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<string?>("localStorage.getItem", ChatsKey).SetResult(saved);
        var module = ctx.JSInterop.SetupModule(FrameworkScripts.Widget);
        module.Mode = JSRuntimeMode.Loose;
        module.Setup<Page?>("pageText").SetResult(new Page("/", "Home", PagesText, []));

        var settings = new ChatSettings();
        handler = new StubHandler(request => answer(request) ?? FixtureApi.Answer(request));
        var api = new AgentApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }, settings);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }

    /// <summary>The API with the saved talk's session full: every message to it is refused.</summary>
    private static HttpResponseMessage? FullApi(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath == $"/v1/sessions/{FullSession}/messages"
            ? VisitorRefusals.ChatIsFull()
            : null;

    /// <summary>
    /// A talk of more messages than a chat takes, as the browser saved it before there was a limit.
    /// </summary>
    private static string SavedTalk()
    {
        var turns = Enumerable.Range(1, 60).Select(number => new Turn
        {
            UserText = $"Question {number}",
            Blocks = [new Block { Kind = BlockKind.Text, Text = $"Answer {number}." }],
            Usage = new TurnUsage(6, 1400, 37000, 1200, 4, 0.004m, "USD", 0)
        });
        List<ChatModel> saved = [new() { SessionId = FullSession, Turns = [.. turns] }];
        return JsonSerializer.Serialize(saved, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    /// <summary>The guide's widget, standing as told.</summary>
    private static IRenderedComponent<ChatWidget> Widget(BunitContext ctx, WidgetLayout layout) =>
        ctx.Render<ChatWidget>(parameters => parameters
            .Add(widget => widget.Identity, "guide")
            .Add(widget => widget.Title, "Ask the guide")
            .Add(widget => widget.Layout, layout));

    /// <summary>The bodies of the messages sent, with the session each went to.</summary>
    private static List<(string Session, string Body)> Messages(StubHandler handler) =>
        handler.Requests.Where(request => request.Url.EndsWith("/messages"))
            .Select(request => (request.Url.Split('/')[^2], request.Body!))
            .ToList();

    /// <summary>What is in the box.</summary>
    private static string? Box(IRenderedComponent<ChatWidget> cut) =>
        cut.Find("#composer-input").GetAttribute("value");

    /// <summary>What the browser saved last, which a reload brings back.</summary>
    private static string LastSaved(BunitContext ctx) => (string)ctx.JSInterop.Invocations["localStorage.setItem"]
        .Last(call => (string)call.Arguments[0]! == ChatsKey).Arguments[1]!;

    /// <summary>Types a message, sends it and waits until it was answered or refused.</summary>
    private static void Send(IRenderedComponent<ChatWidget> cut, StubHandler handler, string words)
    {
        int sent = handler.Requests.Count;
        cut.Find("#composer-input").Input(words);
        cut.Find("button.send").Click();
        cut.WaitForState(() => handler.Requests.Count > sent && cut.FindAll("button.send").Count == 1, Patience);
    }

    /// <summary>
    /// However the guide stands, a full chat says so in the API's words, not as an error, with the button, and the
    /// refused words are back in the box.
    /// </summary>
    [TestCase(WidgetLayout.Bar)]
    [TestCase(WidgetLayout.InPlace)]
    public void AFullChat_SaysSo_WithAButton_AndGivesTheWordsBack(WidgetLayout layout)
    {
        using var ctx = Context(SavedTalk(), FullApi, out var handler);
        var cut = Widget(ctx, layout);

        Send(cut, handler, Refused);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain(VisitorRefusals.ChatIsFullWords));
            Assert.That(cut.FindAll(".error"), Is.Empty, "a full chat is no error");
            Assert.That(cut.FindAll(StartNewChat).Select(button => button.TextContent),
                Is.EqualTo(new[] { "Start a new chat" }));
            Assert.That(Box(cut), Is.EqualTo(Refused));
        });
    }

    /// <summary>
    /// The button empties the chat and sends nothing by itself. Sent again, the words open a new chat, and the page's
    /// text goes with them, since the new chat never had it.
    /// </summary>
    [TestCase(WidgetLayout.Bar)]
    [TestCase(WidgetLayout.InPlace)]
    public void TheButton_StartsANewChat_AndLeavesTheSendingToTheVisitor(WidgetLayout layout)
    {
        using var ctx = Context(SavedTalk(), FullApi, out var handler);
        var cut = Widget(ctx, layout);
        Send(cut, handler, Refused);

        foreach (var button in cut.FindAll(StartNewChat)) button.Click();
        Assert.That((cut.FindAll(".turn").Count, Box(cut), Messages(handler).Count), Is.EqualTo((0, Refused, 1)));

        Send(cut, handler, Box(cut)!);
        var last = Messages(handler)[^1];
        Assert.Multiple(() =>
        {
            Assert.That(last.Session, Is.EqualTo(FixtureApi.SessionId));
            Assert.That(last.Body, Does.Contain(Refused).And.Contain(PagesText));
        });
    }

    /// <summary>
    /// A whole talk the visitor opened over the bar closes with the full chat, and leaves no empty panel.
    /// </summary>
    [Test]
    public void AfterTheButton_TheBarHoldsNoTalk()
    {
        using var ctx = Context(SavedTalk(), FullApi, out var handler);
        var cut = Widget(ctx, WidgetLayout.Bar);
        cut.WaitForElement(".agent-total", Patience).Click();
        Send(cut, handler, Refused);

        foreach (var button in cut.FindAll(StartNewChat)) button.Click();

        Assert.That(cut.FindAll(".agent-talk"), Is.Empty);
    }

    /// <summary>A reload before the button brings the line and the button back, and the button the words.</summary>
    [Test]
    public void AReloadOfAFullChat_StillOffersTheNewOne_AndTheWords()
    {
        using var before = Context(SavedTalk(), FullApi, out var sent);
        Send(Widget(before, WidgetLayout.InPlace), sent, Refused);

        using var after = Context(LastSaved(before), FullApi, out _);
        var cut = Widget(after, WidgetLayout.InPlace);
        cut.WaitForState(() => cut.FindAll(".turn").Count > 0, Patience);
        string shown = cut.Markup;
        foreach (var button in cut.FindAll(StartNewChat)) button.Click();

        Assert.Multiple(() =>
        {
            Assert.That(shown, Does.Contain(VisitorRefusals.ChatIsFullWords));
            Assert.That(cut.FindAll(".error"), Is.Empty);
            Assert.That((cut.FindAll(".turn").Count, Box(cut)), Is.EqualTo((0, Refused)));
        });
    }

    /// <summary>A reload after the button shows the new, empty chat, never the full one.</summary>
    [Test]
    public void AReloadAfterTheButton_ShowsAnEmptyChat()
    {
        using var before = Context(SavedTalk(), FullApi, out var sent);
        var left = Widget(before, WidgetLayout.InPlace);
        Send(left, sent, Refused);
        foreach (var button in left.FindAll(StartNewChat)) button.Click();

        using var after = Context(LastSaved(before), FullApi, out _);
        var cut = Widget(after, WidgetLayout.InPlace);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".turn"), Is.Empty);
            Assert.That(cut.FindAll(".widget-greeting"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// The day's cap is a 429 of the same kind, and a new chat doesn't solve it: the visitor reads the door's words
    /// and gets no button, however the guide stands.
    /// </summary>
    [TestCase(WidgetLayout.Bar)]
    [TestCase(WidgetLayout.InPlace)]
    public void TheDaysCap_OffersNoNewChat(WidgetLayout layout)
    {
        using var ctx = Context(null,
            request => request.RequestUri!.AbsolutePath == "/v1/sessions" ? VisitorRefusals.DaysCap() : null,
            out var handler);
        var cut = Widget(ctx, layout);

        Send(cut, handler, Refused);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".notice").Select(notice => notice.TextContent),
                Is.EqualTo(new[] { $"{VisitorRefusals.DaysCapWords} ×" }));
            Assert.That(cut.FindAll(StartNewChat), Is.Empty);
            Assert.That(Box(cut), Is.EqualTo(Refused));
        });
    }

    /// <summary>
    /// A notice over the bar holds it open, even with an empty box, so it never stands over the closed bar's chips.
    /// Its own close, or a press on the orb, puts it away and the bar closes.
    /// </summary>
    [TestCase(".notice button")]
    [TestCase("button.agent-open")]
    public void ANoticeOverTheBar_HoldsItOpen_UntilItIsPutAway(string putAway)
    {
        using var ctx = Context(null,
            request => request.RequestUri!.AbsolutePath == "/v1/sessions" ? VisitorRefusals.DaysCap() : null,
            out var handler);
        var cut = Widget(ctx, WidgetLayout.Bar);
        Send(cut, handler, Refused);

        cut.Find("#composer-input").Input("");
        int closedWithTheNotice = cut.FindAll(".agent-bar.is-closed").Count;
        cut.Find(putAway).Click();

        Assert.Multiple(() =>
        {
            Assert.That(closedWithTheNotice, Is.Zero);
            Assert.That(cut.FindAll(".notice"), Is.Empty);
            Assert.That(cut.FindAll(".agent-bar.is-closed"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>A 429 from something in front of the API says nothing of the chat, so it offers no new one.</summary>
    [Test]
    public void AProxys429_OffersNoNewChat()
    {
        using var ctx = Context(SavedTalk(),
            request => request.RequestUri!.AbsolutePath.EndsWith("/messages") ? VisitorRefusals.FromAProxy() : null,
            out var handler);
        var cut = Widget(ctx, WidgetLayout.InPlace);

        Send(cut, handler, Refused);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".error"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(StartNewChat), Is.Empty);
        });
    }

    /// <summary>
    /// A message that is too long goes back into the box and the chat goes on: the shorter one takes its place in the
    /// same session, and carries the page's text again, which the refused one never delivered.
    /// </summary>
    [Test]
    public void AMessageTooLong_GoesBackIntoTheBox_AndTheShorterOneCarriesThePage()
    {
        bool isRefused = false;
        using var ctx = Context(null, request =>
        {
            if (isRefused || !request.RequestUri!.AbsolutePath.EndsWith("/messages")) return null;
            isRefused = true;
            return VisitorRefusals.TooLong();
        }, out var handler);
        var cut = Widget(ctx, WidgetLayout.InPlace);

        Send(cut, handler, "A very long message");
        string? givenBack = Box(cut);
        string said = cut.Find(".error").TextContent;
        int buttons = cut.FindAll(StartNewChat).Count;
        Send(cut, handler, "A short one");

        var last = Messages(handler)[^1];
        Assert.Multiple(() =>
        {
            Assert.That((givenBack, said, buttons),
                Is.EqualTo(("A very long message", VisitorRefusals.TooLongWords, 0)));
            Assert.That(last.Session, Is.EqualTo(FixtureApi.SessionId));
            Assert.That(last.Body, Does.Contain("A short one").And.Contain(PagesText));
            Assert.That(cut.FindAll(".turn"), Has.Count.EqualTo(1), "the shorter one takes the refused one's place");
        });
    }
}
