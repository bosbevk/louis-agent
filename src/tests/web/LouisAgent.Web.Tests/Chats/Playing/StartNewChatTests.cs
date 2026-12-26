using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Playing;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Chats.Playing;

/// <summary>
/// Leaving a full chat for a new one: the runner lets the chat go and sends nothing, the refused words wait in the box,
/// and a reload never brings the chat left back.
/// </summary>
public class StartNewChatTests
{
    /// <summary>Where the store keeps the chats.</summary>
    private const string ChatsKey = "louis-agent.chats";

    /// <summary>A browser's storage that keeps what is written, so a second runner reads it as a reload does.</summary>
    private sealed class KeptStorage : IJSRuntime
    {
        /// <summary>What is kept, by its key: the stored chats, until a runner saves its own.</summary>
        private readonly Dictionary<string, object?> _kept = new() { [ChatsKey] = StoredChats };

        /// <summary>The chats as they are kept now.</summary>
        public string Chats => (string)_kept[ChatsKey]!;

        /// <summary>A write is kept, and a read answers what was.</summary>
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ReadOrKeep<TValue>(_kept, args!);

        /// <summary>The same, for a caller with a token.</summary>
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => ReadOrKeep<TValue>(_kept, args!);
    }

    /// <summary>
    /// Keeps the value given for a key, or answers the one kept. It is the test's, not the browser's, so a call to it
    /// is no call into the browser.
    /// </summary>
    private static ValueTask<TValue> ReadOrKeep<TValue>(Dictionary<string, object?> kept, object?[] args)
    {
        string key = (string)args[0]!;
        if (args.Length == 1) return ValueTask.FromResult((TValue)kept.GetValueOrDefault(key)!);
        kept[key] = args[1];
        return ValueTask.FromResult(default(TValue)!);
    }

    /// <summary>Two chats as the browser kept them before a turn could say why it was refused.</summary>
    private const string StoredChats =
        """
        [{"sessionId":"sess_now","title":"Rooms","updatedAt":"2026-12-02T09:00:00+00:00",
          "turns":[{"userText":"Hello","stopReason":"end_turn"}]},
         {"sessionId":"sess_before","title":"Dogs","updatedAt":"2026-12-01T09:00:00+00:00",
          "turns":[{"userText":"Do you take dogs?","stopReason":"end_turn"}]}]
        """;

    /// <summary>The browser both runners of a test share.</summary>
    private KeptStorage _browser = null!;

    /// <summary>The API's side: what was asked of it.</summary>
    private StubHandler _handler = null!;

    /// <summary>The time the runners go by.</summary>
    private FakeTimeProvider _clock = null!;

    /// <summary>A browser holding the stored chats, over an API that holds every chat to be full.</summary>
    [SetUp]
    public void KeepTheStoredChats()
    {
        _browser = new KeptStorage();
        _handler = new StubHandler(_ => VisitorRefusals.ChatIsFull());
        _clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
    }

    /// <summary>Lets the API's side go.</summary>
    [TearDown]
    public void LetTheApiGo() => _handler.Dispose();

    /// <summary>The page loaded: a new runner, its chat taken up from the browser.</summary>
    private async Task<ChatRunner> LoadAsync()
    {
        var settings = new ChatSettings();
        var api = new AgentApi(new HttpClient(_handler) { BaseAddress = new Uri("http://localhost/") }, settings);
        var runner = new ChatRunner(api, new ChatStore(_browser, settings), new ChatText(),
            () => Task.FromResult("sess_new"), _clock);
        await runner.ResumeAsync();
        return runner;
    }

    /// <summary>The page loaded, and a message refused because the chat is full.</summary>
    private async Task<ChatRunner> LoadAndBeRefusedAsync()
    {
        var runner = await LoadAsync();
        runner.Draft = "And breakfast?";
        await runner.SendAsync();
        return runner;
    }

    /// <summary>A chat kept before turns had a refusal is still read, with none and not left.</summary>
    [Test]
    public async Task AChatStoredBefore_IsStillRead()
    {
        var runner = await LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(runner.Chat?.SessionId, Is.EqualTo("sess_now"));
            Assert.That(runner.Chat?.Refused, Is.Null);
            Assert.That(runner.Chat?.LeftForANewOne, Is.False);
        });
    }

    /// <summary>A reload of a full chat still knows why its last message was refused, and its words.</summary>
    [Test]
    public async Task AReloadBeforeLeaving_StillKnowsWhy()
    {
        await LoadAndBeRefusedAsync();

        var reloaded = await LoadAsync();

        var refused = reloaded.Chat?.Refused;
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Refusal, Is.EqualTo(MessageRefusal.ChatIsFull));
            Assert.That(refused?.UserText, Is.EqualTo("And breakfast?"));
            Assert.That(refused?.Error, Is.EqualTo(VisitorRefusals.ChatIsFullWords));
        });
    }

    /// <summary>
    /// Why a message was refused is kept by its name and read back the same, so a kept chat never depends on the order
    /// of the reasons in the code.
    /// </summary>
    [Test]
    public async Task WhyItWasRefused_IsKeptByItsName()
    {
        await LoadAndBeRefusedAsync();

        var reloaded = await LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(_browser.Chats, Does.Contain("\"refusal\":\"chat-is-full\""));
            Assert.That(reloaded.Chat?.Refused?.Refusal, Is.EqualTo(MessageRefusal.ChatIsFull));
        });
    }

    /// <summary>
    /// Left, the chat is gone from the page with its notice, the words stay in the box, the page is told, and nothing
    /// is sent.
    /// </summary>
    [Test]
    public async Task Leaving_LetsTheChatGo_AndSendsNothing()
    {
        var runner = await LoadAndBeRefusedAsync();
        runner.Notice = "Something went wrong.";
        int asked = _handler.Requests.Count;
        bool? hadAChat = null;
        runner.Changed += () => hadAChat = runner.Chat is not null;

        await runner.StartNewChatAsync();

        Assert.Multiple(() =>
        {
            Assert.That(hadAChat, Is.False, "the page is told once the chat is gone");
            Assert.That(runner.Notice, Is.Null);
            Assert.That(runner.Draft, Is.EqualTo("And breakfast?"));
            Assert.That(_handler.Requests, Has.Count.EqualTo(asked));
        });
    }

    /// <summary>After a reload the box is empty, so leaving puts the refused words in it.</summary>
    [Test]
    public async Task LeavingAfterAReload_PutsTheWordsInTheBox()
    {
        await LoadAndBeRefusedAsync();
        var reloaded = await LoadAsync();

        await reloaded.StartNewChatAsync();

        Assert.That(reloaded.Draft, Is.EqualTo("And breakfast?"));
    }

    /// <summary>Words the visitor is writing are never replaced by the refused ones.</summary>
    [Test]
    public async Task Leaving_KeepsWhatTheVisitorIsWriting()
    {
        var runner = await LoadAndBeRefusedAsync();
        runner.Draft = "Do you have parking?";

        await runner.StartNewChatAsync();

        Assert.That(runner.Draft, Is.EqualTo("Do you have parking?"));
    }

    /// <summary>A reload after leaving starts empty: neither the chat left nor an older one comes back.</summary>
    [Test]
    public async Task AReloadAfterLeaving_BringsNoChatBack()
    {
        var runner = await LoadAndBeRefusedAsync();
        await runner.StartNewChatAsync();

        var reloaded = await LoadAsync();

        Assert.That(reloaded.Chat?.SessionId, Is.Null);
    }

    /// <summary>While an answer streams the chat stays, so the answer has somewhere to go.</summary>
    [Test]
    public async Task WhileAnAnswerStreams_TheChatStays()
    {
        var runner = await LoadAsync();
        runner.Draft = "And breakfast?";
        string? during = null;
        var leaving = Task.CompletedTask;
        runner.Changed += () =>
        {
            if (!runner.Streaming || during is not null) return;
            leaving = runner.StartNewChatAsync();
            during = runner.Chat?.SessionId ?? "none";
        };

        await runner.SendAsync();
        await leaving;

        Assert.That(during, Is.EqualTo("sess_now"));
    }

    /// <summary>A chat that asked to go on past its budget no longer checks its ask once it is left.</summary>
    [Test]
    public async Task Leaving_StopsTheChecksOfItsAsk()
    {
        var runner = await LoadAsync();
        runner.Chat!.Turns[^1].AsksToGoOn = true;
        runner.Chat = null;
        await runner.ResumeAsync();
        await SettleAsync();
        int asked = _handler.Requests.Count;

        await runner.StartNewChatAsync();
        _clock.Advance(TimeSpan.FromMinutes(1));
        await SettleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(1), "the chat checked its ask while it was open");
            Assert.That(_handler.Requests, Has.Count.EqualTo(asked));
        });
    }

    /// <summary>Gives what runs in the background its turn.</summary>
    private static async Task SettleAsync()
    {
        for (int tries = 0; tries < 100; tries++) await Task.Yield();
    }
}
