using LouisAgent.Web.Chats.Calls.Windows;
using System.Net;
using System.Text;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Components.Site.Showroom.Mock;
using LouisAgent.Web.Components.Site.Showroom.Mock.Live;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Tests.Chats.Playing;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Site.Showroom.Mock.Live;

/// <summary>
/// A business's agent, live, in the corner of its mocked website. A question opens a
/// session as the business, the mock's own page goes with it, and a place the agent shows is handed on, as a recorded
/// one is.
/// </summary>
public class MockLiveChatTests
{
    private const string Hint = "Try: a room for Friday, with our dog?";

    /// <summary>A turn in which the guesthouse's agent shows the garden room, and nothing else.</summary>
    private const string ShowPageStream = """
                                          event: message_start
                                          data: {"type":"message_start","message":{"session_id":"sess_fixture","role":"assistant"}}

                                          event: content_block_start
                                          data: {"type":"content_block_start","index":0,"content_block":{"type":"tool_use","id":"toolu_show","name":"ShowPage","input":{"path":"/rooms/garden"}}}

                                          event: content_block_stop
                                          data: {"type":"content_block_stop","index":0}

                                          event: message_delta
                                          data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"input_tokens":1,"output_tokens":1,"requests":1}}

                                          event: message_stop
                                          data: {"type":"message_stop"}

                                          """;

    /// <summary>
    /// A context with what the chat asks for, over the stub API, which remembers what was sent; with a stream, a
    /// message is answered with it instead of the recorded turn, and with a refusal it is refused while there is one.
    /// </summary>
    private static BunitContext Context(out StubHandler handler, string? stream = null,
        Func<HttpResponseMessage?>? refusal = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        handler = new StubHandler(request =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/messages")) return FixtureApi.Answer(request);
            if (refusal?.Invoke() is { } refused) return refused;
            if (stream is null) return FixtureApi.Answer(request);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(stream, Encoding.UTF8, "text/event-stream")
            };
        });
        var api = new AgentApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }, settings);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }

    /// <summary>
    /// The guesthouse's mock with its agent live, what it shows kept in <paramref name="shown"/>; with
    /// <paramref name="left"/>, it offers the way back to the recording and counts each time it's taken.
    /// </summary>
    private static IRenderedComponent<SiteMock> Mock(BunitContext ctx, List<Block>? shown = null,
        List<bool>? left = null, Block? asked = null, string? secret = null)
    {
        RenderFragment live = builder =>
        {
            builder.OpenComponent<MockLiveChat>(0);
            builder.AddComponentParameter(1, nameof(MockLiveChat.Identity), "seemeeu-guesthouse");
            builder.AddComponentParameter(2, nameof(MockLiveChat.Hint), Hint);
            builder.AddComponentParameter(3, nameof(MockLiveChat.ToolCalled),
                EventCallback.Factory.Create<Block>(new object(), block => shown?.Add(block)));
            builder.AddComponentParameter(4, nameof(MockLiveChat.Placeholder), "Ask Seemeeu…");
            if (left is not null)
                builder.AddComponentParameter(5, nameof(MockLiveChat.Left),
                    EventCallback.Factory.Create(new object(), () => left.Add(true)));
            if (asked is not null)
                builder.AddComponentParameter(6, nameof(MockLiveChat.Asked), new WindowAsk(asked, secret));
            builder.CloseComponent();
        };
        return ctx.Render<SiteMock>(parameters => parameters
            .Add(mock => mock.Address, "seemeeu.example")
            .Add(mock => mock.Business, "Seemeeu")
            .Add(mock => mock.Colours, new MockColours("#0b3a4a", "#e9dcc3", "#fbf8f2", "#14262d"))
            .Add(mock => mock.HeroLine, "Four rooms by the beach.")
            .Add(mock => mock.Agent, live));
    }

    /// <summary>
    /// The guide's ask to the guesthouse as its stream has it so far: the visitor's words, the guesthouse's session,
    /// and its answer under way, with the place it showed.
    /// </summary>
    private static Block GuidesAsk() => new()
    {
        Kind = BlockKind.Tool,
        ToolName = Delegation.AskToolName,
        ToolInput = """{"address":"seemeeu-guesthouse","message":"A room for Friday, with our dog?"}""",
        SubSessionId = "sess_shop",
        SubTurn = new Turn
        {
            Blocks =
            [
                new Block
                {
                    Kind = BlockKind.Tool,
                    ToolName = "ShowPage",
                    ToolInput = """{"path":"/rooms/garden"}""",
                    ToolResult = "Shown"
                },
                new Block
                {
                    Kind = BlockKind.Text,
                    Text = "The garden room takes dogs."
                }
            ]
        }
    };

    /// <summary>
    /// While the guide asks the guesthouse, its window shows the
    /// visitor's words and the answer as it comes, moves the website to the place it shows, and waits for the answer to
    /// end before the visitor may write.
    /// </summary>
    [Test]
    public void WhileTheGuideAsks_TheWindowShowsTheTalk_AndWaits()
    {
        using var ctx = Context(out _);
        ctx.Services.AddSingleton(new AgentWindows());
        var shown = new List<Block>();

        var cut = Mock(ctx, shown, asked: GuidesAsk());

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".user-text").TextContent, Is.EqualTo("A room for Friday, with our dog?"));
            Assert.That(cut.Find(".markdown").TextContent, Does.Contain("The garden room takes dogs."));
            Assert.That(shown.Select(block => block.ToolName), Is.EqualTo(new[] { "ShowPage" }));
            Assert.That(cut.FindAll("button.prompt-button"), Is.Empty);
            Assert.That(cut.FindAll("button.send"), Is.Empty, "the answer is still coming");
        });
    }

    /// <summary>
    /// Once the guesthouse has answered, the visitor carries on in its window, in the same session: their next message
    /// goes to that session, with the secret of the guide's chat it was asked from, and no new one is opened.
    /// </summary>
    [Test]
    public void OnceTheAnswerEnds_TheVisitorCarriesOnInThatSession()
    {
        using var ctx = Context(out var handler);
        var windows = new AgentWindows();
        ctx.Services.AddSingleton(windows);
        var ask = GuidesAsk();
        var cut = Mock(ctx, asked: ask, secret: "the-guides-secret");

        ask.ToolResult = "The garden room takes dogs.";
        cut.InvokeAsync(windows.Move);
        cut.WaitForState(() => cut.FindAll("button.send").Count == 1, TimeSpan.FromSeconds(10));
        cut.Find("#composer-input").Input("Book it");
        cut.Find("button.send").Click();
        cut.WaitForState(() => cut.FindAll(".turn").Count == 2, TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Select(r => (r.Method.Method, new Uri(r.Url).AbsolutePath)),
                Does.Contain(("POST", "/v1/sessions/sess_shop/messages")));
            Assert.That(handler.Requests.Where(r => new Uri(r.Url).AbsolutePath == "/v1/sessions"), Is.Empty);
            Assert.That(ctx.Services.GetRequiredService<ChatSettings>().Secrets.Of("sess_shop"),
                Is.EqualTo("the-guides-secret"), "the session answers to the guide's chat's secret");
        });
    }

    /// <summary>
    /// Before the first question the chat offers one to tap (as mockup 4 draws it), in a box that names the business.
    /// </summary>
    [Test]
    public void BeforeTheFirstQuestion_TheHintShows()
    {
        using var ctx = Context(out _);

        var cut = Mock(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".chat-panel-body button.prompt-button .prompt-button-words").TextContent,
                Is.EqualTo(Hint));
            Assert.That(cut.Find(".chat-panel-body .prompt-button-lead").TextContent, Is.EqualTo("Tap to ask"));
            Assert.That(cut.Find("#composer-input").GetAttribute("placeholder"), Is.EqualTo("Ask Seemeeu…"));
        });
    }

    /// <summary>Tapping the hint asks it, as if the visitor had typed it.</summary>
    [Test]
    public void TappingTheHint_AsksIt()
    {
        using var ctx = Context(out var handler);
        var cut = Mock(ctx);

        cut.Find("button.prompt-button").Click();
        cut.WaitForState(() => cut.FindAll(".turn").Count == 1 && cut.FindAll("button.send").Count == 1,
            TimeSpan.FromSeconds(10));

        var sent = handler.Requests.Single(r => r.Url.EndsWith("/messages")).Body!;
        Assert.That(sent, Does.Contain(Hint));
    }

    /// <summary>
    /// The way back to the recording is offered when the demo asks for one, and taking it tells the demo; without it,
    /// there's none.
    /// </summary>
    [Test]
    public void TheWayBack_IsOffered_AndTaken()
    {
        using var ctx = Context(out _);
        var left = new List<bool>();
        var without = Mock(ctx);
        var with = Mock(ctx, left: left);

        with.Find("button[data-part=watch-recording]").Click();

        Assert.Multiple(() =>
        {
            Assert.That(without.FindAll("[data-part=watch-recording]"), Is.Empty);
            Assert.That(with.Find("[data-part=watch-recording]").TextContent, Is.EqualTo("Watch the recording"));
            Assert.That(left, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A question opens a session as the business, with no toolsets of its own, and the turn shows, without a usage
    /// line.
    /// </summary>
    [Test]
    public void AQuestion_OpensASession_AsTheBusiness()
    {
        using var ctx = Context(out var handler);
        var cut = Mock(ctx);

        Send(cut, "A room for Friday, with our dog?");

        var opened = handler.Requests.Single(r => r.Method == HttpMethod.Post && r.Url.EndsWith("/v1/sessions"));
        Assert.That(opened.Body,
            Does.Contain("\"identity\":\"seemeeu-guesthouse\"").And.Contain("\"toolsets\":[]"));
        Assert.That(cut.FindAll(".turn"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll(".usage"), Is.Empty, "a customer never sees tokens on a business's website");
    }

    /// <summary>
    /// The agent reads the business's website, not the site it sits in: the mock's page goes with the first question,
    /// not again from the same page, and again once the website is on another.
    /// </summary>
    [Test]
    public void TheMocksPage_GoesWithTheFirstQuestion_AndAgainOnAnotherPage()
    {
        using var ctx = Context(out var handler);
        var module = ctx.JSInterop.SetupModule(FrameworkScripts.Mock);
        module.Setup<Page?>("pageOf", _ => true).SetResult(new Page("/", "Seemeeu", "Four rooms by the beach.",
            [new PageArea("/rooms", "Rooms (page)"), new PageArea("/rooms/garden", "The garden room")]));
        var cut = Mock(ctx);

        Send(cut, "Do you take dogs?");
        Send(cut, "And breakfast?");
        module.Setup<Page?>("pageOf", _ => true).SetResult(new Page("/rooms", "Seemeeu", "Rooms.", []));
        Send(cut, "Which room is that?");

        var bodies = handler.Requests.Where(r => r.Url.EndsWith("/messages")).Select(r => r.Body!).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(bodies, Has.Count.EqualTo(3));
            Assert.That(bodies[0], Does.Contain("\"url\":\"/\"").And.Contain("The garden room"));
            Assert.That(bodies[1], Does.Not.Contain("The garden room"), "the same page goes once");
            Assert.That(bodies[2], Does.Contain("\"url\":\"/rooms\""));
        });
    }

    /// <summary>A place the agent shows is handed on as the turn streams, so the demo moves the website.</summary>
    [Test]
    public void AShowPageCall_IsHandedOn()
    {
        using var ctx = Context(out _, ShowPageStream);
        var shown = new List<Block>();
        var cut = Mock(ctx, shown);

        Send(cut, "Do you take dogs?");

        Assert.That(shown.Select(ShowPageCall.PathOf), Is.EqualTo(new[] { "/rooms/garden" }));
    }

    /// <summary>
    /// A full chat in the business's window says so in the API's words and offers a new one: the button empties the
    /// window, the words stay in the box, and the next message opens a new session with the website's page.
    /// </summary>
    [Test]
    public void AFullChat_OffersANewOne_ThatOpensASessionOfItsOwn()
    {
        bool isFull = false;
        using var ctx = Context(out var handler, refusal: () => isFull ? VisitorRefusals.ChatIsFull() : null);
        ctx.JSInterop.SetupModule(FrameworkScripts.Mock).Setup<Page?>("pageOf", _ => true)
            .SetResult(new Page("/", "Seemeeu", "Four rooms by the beach.", []));
        var cut = Mock(ctx);
        Send(cut, "Do you take dogs?");

        isFull = true;
        Send(cut, "And breakfast?");
        string said = cut.Markup;
        isFull = false;
        foreach (var button in cut.FindAll(StartNewChat)) button.Click();
        var afterTheButton = (cut.FindAll(".turn").Count, cut.Find("#composer-input").GetAttribute("value"));
        Send(cut, "And breakfast?");

        Assert.Multiple(() =>
        {
            Assert.That(said, Does.Contain(VisitorRefusals.ChatIsFullWords).And.Contain("Start a new chat</button>"));
            Assert.That(afterTheButton, Is.EqualTo((0, "And breakfast?")));
            Assert.That(handler.Requests.Count(r => r.Url.EndsWith("/v1/sessions")), Is.EqualTo(2));
            Assert.That(handler.Requests[^1].Body, Does.Contain("Four rooms by the beach."));
        });
    }

    /// <summary>
    /// A full talk the guide began in the window stays left: the guide's stream moving on doesn't bring it back.
    /// </summary>
    [Test]
    public void AFullTalkTheGuideBegan_StaysLeft_WhenTheGuideMovesOn()
    {
        using var ctx = Context(out var handler, refusal: VisitorRefusals.ChatIsFull);
        var windows = new AgentWindows();
        ctx.Services.AddSingleton(windows);
        var ask = GuidesAsk();
        ask.ToolResult = "The garden room takes dogs.";
        var cut = Mock(ctx, asked: ask, secret: "the-guides-secret");
        Send(cut, "Book it");

        foreach (var button in cut.FindAll(StartNewChat)) button.Click();
        cut.InvokeAsync(windows.Move);
        cut.Render();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Select(r => new Uri(r.Url).AbsolutePath),
                Does.Contain("/v1/sessions/sess_shop/messages"));
            Assert.That(cut.FindAll(".turn"), Is.Empty);
            Assert.That(cut.Find("#composer-input").GetAttribute("value"), Is.EqualTo("Book it"));
        });
    }

    /// <summary>
    /// A message that is too long goes back into the box, and the shorter one carries the website's page again.
    /// </summary>
    [Test]
    public void AMessageTooLong_GoesBackIntoTheBox_AndThePageGoesAgain()
    {
        bool isTooLong = true;
        using var ctx = Context(out var handler, refusal: () => isTooLong ? VisitorRefusals.TooLong() : null);
        ctx.JSInterop.SetupModule(FrameworkScripts.Mock).Setup<Page?>("pageOf", _ => true)
            .SetResult(new Page("/", "Seemeeu", "Four rooms by the beach.", []));
        var cut = Mock(ctx);

        Send(cut, "A very long message");
        string? givenBack = cut.Find("#composer-input").GetAttribute("value");
        isTooLong = false;
        cut.Find("#composer-input").Input("Do you take dogs?");
        cut.Find("button.send").Click();
        cut.WaitForState(() => handler.Requests.Count(r => r.Url.EndsWith("/messages")) == 2 &&
                               cut.FindAll("button.send").Count == 1, TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(givenBack, Is.EqualTo("A very long message"));
            Assert.That(handler.Requests[^1].Body,
                Does.Contain("Do you take dogs?").And.Contain("Four rooms by the beach."));
        });
    }

    /// <summary>The button that leaves a full chat.</summary>
    private const string StartNewChat = "[data-part=start-new-chat]";

    /// <summary>Types a message into the chat's composer, sends it and waits for the turn to show and end.</summary>
    private static void Send(IRenderedComponent<SiteMock> cut, string text)
    {
        var turns = cut.FindAll(".turn").Count;
        cut.Find("#composer-input").Input(text);
        cut.Find("button.send").Click();
        cut.WaitForState(() => cut.FindAll(".turn").Count > turns && cut.FindAll("button.send").Count == 1,
            TimeSpan.FromSeconds(10));
    }
}
