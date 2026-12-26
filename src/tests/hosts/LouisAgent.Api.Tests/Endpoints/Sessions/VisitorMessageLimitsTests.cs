using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using LouisAgent.Api.Config;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Prompts;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Windows;
using LouisAgent.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Sessions;

/// <summary>
/// A visitor's chat takes the host's number of messages, each of the host's length: one more, or a longer one, is
/// refused in plain words before a model is asked or anything of it is kept. A caller with the key or a sign-in isn't
/// held to either, nor is a chat no visitor opened.
/// </summary>
public class VisitorMessageLimitsTests
{
    private const string Key = "test-key";

    /// <summary>The header a test names the signed-in person in.</summary>
    private const string PersonHeader = "X-Test-Person";

    /// <summary>The words a visitor reads once the chat has had its two messages.</summary>
    private const string ChatIsFull = "This chat has reached its 2 messages. Start a new chat to carry on.";

    /// <summary>The words a visitor reads when a message is over the length.</summary>
    private const string IsTooLong = "That message is too long for this chat. Send a shorter one.";

    /// <summary>The open identity a visitor talks to.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>Two messages a chat, of twenty characters.</summary>
    private static OpenDoorOptions Door => new()
    {
        Identities = ["guide"],
        SessionsPerDay = 5,
        MessagesPerChat = 2,
        MessageCharacters = 20
    };

    /// <summary>
    /// The last message the count allows is answered, and the next is refused with the count, as the model providers
    /// name a limit: no model is asked, and the chat keeps no more turns.
    /// </summary>
    [Test]
    public async Task AMessagePastTheCount_IsRefused_BeforeAModelIsAsked()
    {
        var model = Answers();
        var store = new InMemorySessionStore();
        await using var app = await StartAsync(model, store);
        var visitor = await OpenAsync(app);

        await SendAsync(app, visitor, "one");
        var second = await SendAsync(app, visitor, "two");
        var third = await SendAsync(app, visitor, "three");

        int kept = (await store.LoadAsync(visitor.Chat))!.Turns.Count;
        Assert.Multiple(() =>
        {
            Assert.That(second.Status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(third, Is.EqualTo(
                new Said(HttpStatusCode.TooManyRequests, ApiErrorKind.RateLimit.Wire(), ChatIsFull)));
            Assert.That((model.Requests.Count, kept), Is.EqualTo((2, 2)));
        });
    }

    /// <summary>
    /// A message as long as the limit is answered, and one character more is refused: no model is asked, no turn is
    /// counted, neither its text nor its photo is kept, and a shorter message is answered after it.
    /// </summary>
    [Test]
    public async Task AMessagePastTheLength_IsRefused_BeforeAnythingIsKept()
    {
        var model = Answers();
        await using var app = await StartAsync(model);
        var visitor = await OpenAsync(app);
        var photo = new AttachmentRequest("photo.png", null, [1, 2, 3], "image/png");
        var notes = new AttachmentRequest("notes.txt", "some notes");

        var tooLong = await SendAsync(app, visitor, new SendMessageRequest(new string('x', 21), [photo, notes]));
        var session = (await app.Services.GetRequiredService<AgentSessions>()
            .GetAsync(visitor.Chat, SessionCaller.Operator)).Session!;
        var kept = (session.Turns, session.Files.Find("photo.png"), session.Attachments.Count);
        int asked = model.Requests.Count;
        var atTheLimit = await SendAsync(app, visitor, new string('x', 20));

        Assert.Multiple(() =>
        {
            Assert.That(tooLong, Is.EqualTo(
                new Said(HttpStatusCode.RequestEntityTooLarge, ApiErrorKind.RequestTooLarge.Wire(), IsTooLong)));
            Assert.That(kept.Item1, Is.Zero, "no turn");
            Assert.That(kept.Item2, Is.Null, "no photo");
            Assert.That(kept.Item3, Is.Zero, "no text");
            Assert.That(asked, Is.Zero);
            Assert.That(atTheLimit.Status, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>
    /// The page a message carries, and a window's page, are part of its length: short words don't carry a long page.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ALongPage_MakesAMessageTooLong(bool inAWindow)
    {
        var model = Answers();
        await using var app = await StartAsync(model);
        var visitor = await OpenAsync(app);
        var page = new PageRequest("/", "Home", new string('x', 20));
        var message = inAWindow
            ? new SendMessageRequest("hi", null, Windows: [new WindowPageRequest("acme", page)])
            : new SendMessageRequest("hi", null, page);

        var answer = await SendAsync(app, visitor, message);

        Assert.That((answer.Status, model.Requests.Count), Is.EqualTo((HttpStatusCode.RequestEntityTooLarge, 0)));
    }

    /// <summary>
    /// What is attached is part of the length, with the lines the prompt puts around it: many short texts, one long
    /// one, or many with nothing in them make a message too long, and nothing attached is kept and no model is asked.
    /// </summary>
    [TestCase(Attached.ManyShortTexts)]
    [TestCase(Attached.OneLongText)]
    [TestCase(Attached.EmptyTexts)]
    [TestCase(Attached.EmptyPhotos)]
    public async Task WhatIsAttached_MakesAMessageTooLong(Attached attached)
    {
        var model = Answers();
        var door = Door;
        door.MessageCharacters = 100;
        await using var app = await StartAsync(model, door: door);
        var visitor = await OpenAsync(app);
        var attachments = AttachmentsOf(attached);

        var answer = await SendAsync(app, visitor, new SendMessageRequest("hi", attachments));

        var session = (await app.Services.GetRequiredService<AgentSessions>()
            .GetAsync(visitor.Chat, SessionCaller.Operator)).Session!;
        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo(
                new Said(HttpStatusCode.RequestEntityTooLarge, ApiErrorKind.RequestTooLarge.Wire(), IsTooLong)));
            Assert.That((model.Requests.Count, session.Turns), Is.EqualTo((0, 0)));
            Assert.That(session.Attachments, Is.Empty, "no text");
            Assert.That(attachments.Select(one => session.Files.Find(one.Name)), Is.All.Null, "no photo");
        });
    }

    /// <summary>
    /// Words, a text and a photo whose prompt is as long as the limit are answered, and refused by a limit of one
    /// character less.
    /// </summary>
    [TestCase(0, HttpStatusCode.OK)]
    [TestCase(-1, HttpStatusCode.RequestEntityTooLarge)]
    public async Task WordsAndWhatIsAttached_AreOneLength(int spare, HttpStatusCode status)
    {
        var message = new SendMessageRequest("hi",
            [new AttachmentRequest("abc", "12345"), new AttachmentRequest("de", null, [1, 2, 3], "image/png")]);
        var door = Door;
        door.MessageCharacters = TurnPrompt.Of(message, new ApiLimits()).Length + spare;
        await using var app = await StartAsync(Answers(), door: door);
        var visitor = await OpenAsync(app);

        var answer = await SendAsync(app, visitor, message);

        Assert.That(answer.Status, Is.EqualTo(status));
    }

    /// <summary>
    /// In the same visitor's chat, a caller with the key and a signed-in person attach what a visitor may not.
    /// </summary>
    [TestCase(Key, null)]
    [TestCase(null, "ann")]
    public async Task ACallerWithTheKeyOrASignIn_AttachesWhatAVisitorMayNot(string? key, string? person)
    {
        await using var app = await StartAsync(Answers());
        var visitor = await OpenAsync(app);
        var known = visitor with
        {
            Key = key,
            Person = person
        };
        var message = new SendMessageRequest("hi", AttachmentsOf(Attached.EmptyPhotos));

        var visitors = await SendAsync(app, visitor, message);
        var theirs = await SendAsync(app, known, message);

        Assert.That((visitors.Status, theirs.Status),
            Is.EqualTo((HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.OK)));
    }

    /// <summary>A message with no words, that only carries an answer on, is one of the chat's messages too.</summary>
    [Test]
    public async Task ACarryOnPastTheCount_IsRefused()
    {
        await using var app = await StartAsync(Answers());
        var visitor = await OpenAsync(app);
        await SendAsync(app, visitor, "one");
        await SendAsync(app, visitor, "two");

        var carriedOn = await SendAsync(app, visitor, new SendMessageRequest(null, null, CarryOn: true));

        Assert.That(carriedOn.Words, Is.EqualTo(ChatIsFull));
    }

    /// <summary>A message whose answer failed counts as one the visitor sent.</summary>
    [Test]
    public async Task AMessageWhoseAnswerFailed_Counts()
    {
        var model = new FakeChatClient(_ => throw new InvalidOperationException("the model broke"),
            _ => Words("two"), _ => Words("three"));
        await using var app = await StartAsync(model);
        var visitor = await OpenAsync(app);
        await SendAsync(app, visitor, "one");
        await SendAsync(app, visitor, "two");

        var third = await SendAsync(app, visitor, "three");

        Assert.That(third.Status, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    /// <summary>
    /// The count is the chat's: a restart, or the same visitor at another address, doesn't begin it again.
    /// </summary>
    [Test]
    public async Task AFullChat_StaysFull_AfterARestartAndFromAnotherAddress()
    {
        var store = new InMemorySessionStore();
        var before = await StartAsync(Answers(), store);
        var visitor = await OpenAsync(before);
        await SendAsync(before, visitor, "one");
        await SendAsync(before, visitor, "two");
        await before.DisposeAsync();

        await using var after = await StartAsync(Answers(), store);
        var elsewhere = await SendAsync(after, visitor with { Address = "198.51.100.7" }, "three");

        Assert.That(elsewhere.Words, Is.EqualTo(ChatIsFull));
    }

    /// <summary>
    /// In the same visitor's chat, a caller with the key and a signed-in person are held to neither limit.
    /// </summary>
    [TestCase(Key, null)]
    [TestCase(null, "ann")]
    public async Task ACallerWithTheKeyOrASignIn_IsNotHeld(string? key, string? person)
    {
        await using var app = await StartAsync(Answers());
        var visitor = await OpenAsync(app);
        await SendAsync(app, visitor, "one");
        await SendAsync(app, visitor, "two");

        var known = visitor with
        {
            Key = key,
            Person = person
        };
        var visitorsThird = await SendAsync(app, visitor, "three");
        var theirs = await SendAsync(app, known, new string('x', 100));

        Assert.That((visitorsThird.Status, theirs.Status),
            Is.EqualTo((HttpStatusCode.TooManyRequests, HttpStatusCode.OK)));
    }

    /// <summary>
    /// A chat a signed-in person opened is no visitor's, whatever the door's limits, while a visitor's beside it is
    /// held.
    /// </summary>
    [Test]
    public async Task APersonsOwnChat_IsNotHeld()
    {
        await using var app = await StartAsync(Answers());
        var person = await OpenAsync(app, new Caller("") { Person = "ann" });
        var visitor = await OpenAsync(app);

        var persons = await SendAsync(app, person, new string('x', 100));
        var visitors = await SendAsync(app, visitor, new string('x', 100));

        Assert.That((persons.Status, visitors.Status),
            Is.EqualTo((HttpStatusCode.OK, HttpStatusCode.RequestEntityTooLarge)));
    }

    /// <summary>A door built in code with no messages, or no length, takes none: it never means no limit.</summary>
    [TestCase(0, 20, HttpStatusCode.TooManyRequests)]
    [TestCase(-1, 20, HttpStatusCode.TooManyRequests)]
    [TestCase(2, 0, HttpStatusCode.RequestEntityTooLarge)]
    [TestCase(2, -1, HttpStatusCode.RequestEntityTooLarge)]
    public async Task ALimitOfNone_TakesNoMessage(int messages, int characters, HttpStatusCode status)
    {
        var door = Door;
        door.MessagesPerChat = messages;
        door.MessageCharacters = characters;
        await using var app = await StartAsync(Answers(), door: door);
        var visitor = await OpenAsync(app);

        var first = await SendAsync(app, visitor, "hi");

        Assert.That(first.Status, Is.EqualTo(status));
    }

    /// <summary>What a message past the length has attached.</summary>
    public enum Attached
    {
        /// <summary>Texts that each fit, and together don't.</summary>
        ManyShortTexts,

        /// <summary>One text that is too long by itself.</summary>
        OneLongText,

        /// <summary>Texts with nothing in them, which only the lines around them make too long.</summary>
        EmptyTexts,

        /// <summary>A thousand photos with no name and nothing in them.</summary>
        EmptyPhotos
    }

    /// <summary>What is attached, more than a hundred characters of the prompt together.</summary>
    private static List<AttachmentRequest> AttachmentsOf(Attached attached) => attached switch
    {
        Attached.ManyShortTexts => [.. "abcdef".Select(name => new AttachmentRequest($"{name}", "1234"))],
        Attached.OneLongText => [new AttachmentRequest("a", new string('x', 100))],
        Attached.EmptyTexts => [.. "abcdef".Select(name => new AttachmentRequest($"{name}", ""))],
        Attached.EmptyPhotos =>
            [.. Enumerable.Repeat(new AttachmentRequest("", null, [], "image/png"), 1_000)],
        _ => throw new ArgumentOutOfRangeException(nameof(attached), attached, null)
    };

    /// <summary>Who sends to a chat: the secret their browser holds, and how the API knows them.</summary>
    private sealed record Caller(string Chat, string? Secret = null)
    {
        /// <summary>The key they send; none for a visitor.</summary>
        public string? Key { get; init; }

        /// <summary>The person their cookie names; none for a visitor.</summary>
        public string? Person { get; init; }

        /// <summary>The address they come from.</summary>
        public string Address { get; init; } = "203.0.113.5";

        /// <summary>A request to this path as they send it.</summary>
        public HttpRequestMessage Request(string path, HttpContent content)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Content = content;
            request.Headers.Add("X-Forwarded-For", Address);
            request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
            if (Secret is not null) request.Headers.Add(ApiHeaders.ChatSecret, Secret);
            if (Key is not null) request.Headers.Add("x-api-key", Key);
            if (Person is not null) request.Headers.Add(PersonHeader, Person);
            return request;
        }
    }

    /// <summary>What the API said to a message: its status, and a refusal's kind and words.</summary>
    private sealed record Said(HttpStatusCode Status, string? Kind = null, string? Words = null);

    /// <summary>The API behind the key, with the guide open to visitors, on this model, store and door.</summary>
    private static async Task<WebApplication> StartAsync(IChatClient model, ISessionStore? store = null,
        OpenDoorOptions? door = null)
    {
        store ??= new InMemorySessionStore();
        var app = ApiTestHost.Build(Key, model: model, moreIdentities: [Guide], openDoor: door ?? Door,
            beforeTheGate: PlayThePerson, services: (builder, _) => builder.Services.AddSingleton(store));
        await app.StartAsync();
        return app;
    }

    /// <summary>Signs in the person a request names, as the accounts' cookie does.</summary>
    private static void PlayThePerson(IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Headers[PersonHeader].FirstOrDefault() is { } person)
                context.User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)], "cookie"));
            return next(context);
        });

    /// <summary>The caller, a visitor unless named, opens a chat, and holds its secret from then on.</summary>
    private static async Task<Caller> OpenAsync(WebApplication app, Caller? who = null)
    {
        who ??= new Caller("");
        // A person's own chat is with the host's agent, behind the sign-in; a visitor's is with the open guide.
        string? identity = who.Person is null ? "guide" : null;
        var opening = new CreateSessionRequest(null, null, null, Identity: identity);
        using var request = who.Request("/v1/sessions",
            JsonContent.Create(opening, options: SessionJson.SnakeCase));
        using var response = await app.GetTestClient().SendAsync(request);
        response.EnsureSuccessStatusCode();
        var opened = (await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
        return who with
        {
            Chat = opened.SessionId,
            Secret = opened.Secret
        };
    }

    /// <summary>Sends these words to the caller's chat.</summary>
    private static Task<Said> SendAsync(WebApplication app, Caller who, string words) =>
        SendAsync(app, who, new SendMessageRequest(words, null));

    /// <summary>Sends this message to the caller's chat, and reads its answer to the end, or its refusal.</summary>
    private static async Task<Said> SendAsync(WebApplication app, Caller who, SendMessageRequest message)
    {
        using var request = who.Request($"/v1/sessions/{who.Chat}/messages", JsonContent.Create(message));
        using var response = await app.GetTestClient().SendAsync(request);
        if (response.IsSuccessStatusCode)
        {
            await response.Content.ReadAsStringAsync();
            return new Said(response.StatusCode);
        }

        var error = (await response.Content.ReadFromJsonAsync<ApiError>())!.Error;
        return new Said(response.StatusCode, error.Type, error.Message);
    }

    /// <summary>A model with more answers than a chat here takes messages.</summary>
    private static FakeChatClient Answers() =>
        new([.. Enumerable.Repeat<Func<IList<ChatMessage>, ChatResponse>>(_ => Words("answered"), 5)]);

    /// <summary>The model says this.</summary>
    private static ChatResponse Words(string words) => new(new ChatMessage(ChatRole.Assistant, words));
}
