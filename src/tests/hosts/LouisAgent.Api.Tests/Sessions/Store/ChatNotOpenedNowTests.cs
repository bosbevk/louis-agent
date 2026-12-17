using System.Net;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions.Store;

/// <summary>
/// A stored chat that needs something this host doesn't have right now is kept, not gone: every route that would open
/// it answers 503 and says why, the log has the reason, and the chat goes on once what it needs is back. A visitor
/// reads a plain sentence, and a stranger learns nothing.
/// </summary>
/// <remarks>Not run beside other tests: the warning is read from the console, which every test shares.</remarks>
[NonParallelizable]
public class ChatNotOpenedNowTests
{
    private const string Key = "test-key";
    private const string AdminKey = "test-admin-key";

    /// <summary>An identity the open door lets a visitor in as, whose one pack is the switched one.</summary>
    private const string Guide = "guide";

    /// <summary>An identity only the key opens.</summary>
    private const string Keeper = "keeper";

    /// <summary>Why a chat on the switched pack can't open while it is off.</summary>
    private const string Reason =
        $"Toolset '{SwitchedPack.Name}' needs {SwitchedPack.Setting} to be set on this instance.";

    /// <summary>Why a chat on a toolset that says it is off can't open, in the toolset's own words.</summary>
    private const string SaidReason = $"Toolset '{SwitchedPack.Name}' is unavailable: {SwitchedPack.Words}";

    /// <summary>What a visitor reads instead of the reason.</summary>
    private const string PlainWords = "This chat can't be opened right now. It is kept, so please try again later.";

    /// <summary>
    /// Each of the nine routes that open a chat answers the key 503 with the reason, and logs one warning naming the
    /// chat and the reason.
    /// </summary>
    [Test]
    public async Task EveryRouteThatOpensIt_Answers503WithTheReason_AndLogsOneWarning()
    {
        var store = new InMemorySessionStore();
        var lantern = new SwitchedPack();
        string id = await StoredAsync(store, lantern.Pack, OnTheLantern);
        lantern.IsOff = true;
        await using var app = await StartAsync(store, lantern.Pack);
        (HttpMethod Method, string Path, string Key)[] routes =
        [
            (HttpMethod.Get, $"/v1/sessions/{id}", Key),
            (HttpMethod.Get, $"/v1/sessions/{id}/work", Key),
            (HttpMethod.Post, $"/v1/sessions/{id}/cancel", Key),
            (HttpMethod.Post, $"/v1/sessions/{id}/messages", Key),
            (HttpMethod.Get, $"/v1/sessions/{id}/approvals", Key),
            (HttpMethod.Post, $"/v1/sessions/{id}/approvals/continue", Key),
            (HttpMethod.Post, $"/v1/sessions/{id}/approvals/req_1/answer", Key),
            (HttpMethod.Post, $"/v1/sessions/{id}/skills/word-count/decide", Key),
            (HttpMethod.Post, $"/v1/admin/sessions/{id}/mine", AdminKey)
        ];

        var answers = new Dictionary<string, (HttpStatusCode Status, string Message, int Warnings)>();
        foreach (var (method, path, key) in routes)
        {
            var (answer, lines) =
                await TestConsole.ReadWhileAsync(() => AskAsync(app, method, path, ApiKeyHeader, key));
            int warnings = lines.Split(WarningOf(id, Reason)).Length - 1;
            answers[$"{method} {path}"] = (answer.Status, answer.Message, warnings);
        }

        Assert.That(answers.Values, Is.All.EqualTo((HttpStatusCode.ServiceUnavailable, Reason, 1)),
            string.Join("; ", answers));
    }

    /// <summary>
    /// A toolset that says it is off keeps a stored chat as a missing setting does: 503 with its words, one warning,
    /// and the same chat answers once the toolset is back.
    /// </summary>
    [Test]
    public async Task AToolsetThatSaysItIsOff_KeepsTheChat_As503WithItsWords()
    {
        var store = new InMemorySessionStore();
        var lantern = new SwitchedPack(bySaying: true);
        string id = await StoredAsync(store, lantern.Pack, OnTheLantern);
        lantern.IsOff = true;
        await using var app = await StartAsync(store, lantern.Pack, Answers("Lit."));

        var (off, lines) = await TestConsole.ReadWhileAsync(() =>
            AskAsync(app, HttpMethod.Get, $"/v1/sessions/{id}", ApiKeyHeader, Key));
        lantern.IsOff = false;
        var back = await SendAsync(app, id, "And now?");

        Assert.That(off, Is.EqualTo((HttpStatusCode.ServiceUnavailable, SaidReason)));
        Assert.That(lines, Does.Contain(WarningOf(id, SaidReason)));
        Assert.That(back, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>A visitor whose chat sits on a toolset that says it is off reads the plain sentence, not its words.</summary>
    [Test]
    public async Task AVisitor_OnAToolsetThatSaysItIsOff_ReadsAPlainSentence()
    {
        var (app, _, chat) = await AVisitorsChatThatCantOpenAsync(bySaying: true);
        await using var __ = app;

        var (answer, lines) = await TestConsole.ReadWhileAsync(() =>
            AskAsync(app, HttpMethod.Get, $"/v1/sessions/{chat.SessionId}", ApiHeaders.ChatSecret, chat.Secret!));

        Assert.That(answer, Is.EqualTo((HttpStatusCode.ServiceUnavailable, PlainWords)));
        Assert.That(lines, Does.Contain(WarningOf(chat.SessionId, SaidReason)));
    }

    /// <summary>
    /// Once its toolset is back, the same chat answers on the same host, and the model is sent its earlier turn.
    /// </summary>
    [Test]
    public async Task OnceItsToolsetIsBack_TheSameChatAnswers()
    {
        var store = new InMemorySessionStore();
        var lantern = new SwitchedPack();
        string id = await StoredAsync(store, lantern.Pack, OnTheLantern, "Is the gate shut?");
        var model = Answers("Still shut.");
        lantern.IsOff = true;
        await using var app = await StartAsync(store, lantern.Pack, model);

        var off = await SendAsync(app, id, "And now?");
        lantern.IsOff = false;
        var back = await SendAsync(app, id, "And now?");

        Assert.That((off, back), Is.EqualTo((HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK)));
        Assert.That(model.Requests[0].Messages.Select(message => message.Text),
            Is.SupersetOf(new[] { "Is the gate shut?", "And now?" }));
    }

    /// <summary>A chat whose pack or identity this host no longer runs answers 503, naming what is missing.</summary>
    [TestCase(false, $"Unknown toolset(s): {SwitchedPack.Name}.")]
    [TestCase(true, $"This instance runs no identity '{Keeper}'")]
    public async Task ARemovedPackOrIdentity_Answers503_NamingIt(bool identity, string named)
    {
        var store = new InMemorySessionStore();
        var opening = identity
            ? new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()], Identity: Keeper)
            : OnTheLantern;
        string id = await StoredAsync(store, new SwitchedPack().Pack, opening);
        await using var app = await StartAsync(store, pack: null);

        var answer = await AskAsync(app, HttpMethod.Get, $"/v1/sessions/{id}", ApiKeyHeader, Key);

        Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        Assert.That(answer.Message, Does.StartWith(named));
    }

    /// <summary>A visitor reads that the chat is kept and nothing of the host's settings, which the log has.</summary>
    [Test]
    public async Task AVisitor_ReadsAPlainSentence_AndTheLogHasTheReason()
    {
        var (app, _, chat) = await AVisitorsChatThatCantOpenAsync();
        await using var __ = app;

        var (answer, lines) = await TestConsole.ReadWhileAsync(() =>
            AskAsync(app, HttpMethod.Get, $"/v1/sessions/{chat.SessionId}", ApiHeaders.ChatSecret, chat.Secret!));

        Assert.That(answer, Is.EqualTo((HttpStatusCode.ServiceUnavailable, PlainWords)));
        Assert.That(lines, Does.Contain(WarningOf(chat.SessionId, Reason)));
    }

    /// <summary>
    /// Another visitor is told there is no such chat, as for one that never was, and the log says nothing of it.
    /// </summary>
    [Test]
    public async Task AStrangersAsk_IsStill404_AndLogsNothing()
    {
        var (app, _, chat) = await AVisitorsChatThatCantOpenAsync();
        await using var __ = app;

        var (answer, lines) = await TestConsole.ReadWhileAsync(() =>
            AskAsync(app, HttpMethod.Get, $"/v1/sessions/{chat.SessionId}", ApiHeaders.ChatSecret, "a-guess"));

        Assert.That(answer, Is.EqualTo((HttpStatusCode.NotFound, $"Unknown session: {chat.SessionId}")));
        Assert.That(lines, Does.Not.Contain(chat.SessionId));
    }

    /// <summary>Its owner can delete a chat that can't open now, and the stored chat is gone with it.</summary>
    [Test]
    public async Task ItsOwner_CanStillDeleteIt()
    {
        var (app, store, chat) = await AVisitorsChatThatCantOpenAsync();
        await using var __ = app;

        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/v1/sessions/{chat.SessionId}");
        request.Headers.Add(ApiHeaders.ChatSecret, chat.Secret);
        using var deleted = await app.GetTestClient().SendAsync(request);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await store.LoadAsync(chat.SessionId), Is.Null);
    }

    /// <summary>
    /// A pack that breaks while the chat opens is a fault, not a thing the host lacks right now, so it isn't
    /// answered as one.
    /// </summary>
    [Test]
    public async Task AnyOtherFailure_StaysAnError()
    {
        var store = new InMemorySessionStore();
        string id = await StoredAsync(store, new SwitchedPack().Pack, OnTheLantern);
        var breaking = FakePack.Toolset(SwitchedPack.Name, typeof(FakeShopTools), _ => []) with { Skill = null };
        bool broken = false;
        var pack = new FakePack(SwitchedPack.Name,
        [
            breaking with { MissingSettings = _ => broken ? throw new InvalidOperationException("It broke.") : [] }
        ]);
        await using var app = await StartAsync(store, pack);
        broken = true;

        Assert.ThrowsAsync<InvalidOperationException>(() =>
            AskAsync(app, HttpMethod.Get, $"/v1/sessions/{id}", ApiKeyHeader, Key));
    }

    /// <summary>The header the key goes in.</summary>
    private const string ApiKeyHeader = "x-api-key";

    /// <summary>A chat that asks for the switched pack's toolset.</summary>
    private static CreateSessionRequest OnTheLantern => new(null, null, null, [SwitchedPack.Name]);

    /// <summary>The warning the log has for a chat that can't open now.</summary>
    private static string WarningOf(string id, string reason) =>
        $"Chat {id} can't be opened right now, so it answers as unavailable: {reason}";

    /// <summary>A model that answers with these words, keeping what it was asked.</summary>
    private static FakeChatClient Answers(string words) =>
        new(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, words)));

    /// <summary>
    /// A chat the key opened on a host that then stopped, kept in this store, with one message answered when given.
    /// </summary>
    private static async Task<string> StoredAsync(ISessionStore store, IAgentPack pack, CreateSessionRequest opening,
        string? message = null)
    {
        await using var before = await StartAsync(store, pack, Answers("It is shut."));
        var chat = await OpenAsync(before, opening, Key);
        if (message is not null) await SendAsync(before, chat.SessionId, message);
        return chat.SessionId;
    }

    /// <summary>
    /// A chat a visitor opened through the door, on a host started after the pack it needs was switched off.
    /// </summary>
    private static async Task<(WebApplication App, ISessionStore Store, SessionCreatedReply Chat)>
        AVisitorsChatThatCantOpenAsync(bool bySaying = false)
    {
        var store = new InMemorySessionStore();
        var lantern = new SwitchedPack(bySaying);
        await using var before = await StartAsync(store, lantern.Pack);
        var chat = await OpenAsync(before, new CreateSessionRequest(null, null, null, Identity: Guide), key: null);

        lantern.IsOff = true;
        return (await StartAsync(store, lantern.Pack), store, chat);
    }

    /// <summary>
    /// One run of the API over this store, behind its key, with this pack and the two identities beside its own, its
    /// door open to the guide; with no pack it runs neither identity and its door is shut.
    /// </summary>
    private static async Task<WebApplication> StartAsync(ISessionStore store, IAgentPack? pack,
        IChatClient? model = null)
    {
        var door = new OpenDoorOptions
        {
            Identities = [Guide],
            SessionsPerDay = 5
        };
        FakeIdentity[] identities =
        [
            new(Guide, packs: [SwitchedPack.Name], voice: TestAgent.OtherVoice),
            new(Keeper, voice: TestAgent.OtherVoice)
        ];
        var app = ApiTestHost.Build(Key, adminKey: AdminKey, model: model, morePacks: pack is null ? null : [pack],
            moreIdentities: pack is null ? null : identities, openDoor: pack is null ? null : door,
            services: (builder, _) => builder.Services.AddSingleton(store));
        await app.StartAsync();
        return app;
    }

    /// <summary>Opens a chat, with the key or, without one, as a visitor.</summary>
    private static async Task<SessionCreatedReply> OpenAsync(WebApplication app, CreateSessionRequest opening,
        string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        request.Content = JsonContent.Create(opening, options: SessionJson.SnakeCase);
        if (key is not null) request.Headers.Add(ApiKeyHeader, key);
        using var opened = await app.GetTestClient().SendAsync(request);
        opened.EnsureSuccessStatusCode();
        return (await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
    }

    /// <summary>Sends the chat a message with the key, and reads its answer to the end.</summary>
    private static async Task<HttpStatusCode> SendAsync(WebApplication app, string id, string words)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/v1/sessions/{id}/messages");
        request.Content = JsonContent.Create(new SendMessageRequest(words, null));
        request.Headers.Add(ApiKeyHeader, Key);
        using var answer = await app.GetTestClient().SendAsync(request);
        await answer.Content.ReadAsStringAsync();
        return answer.StatusCode;
    }

    /// <summary>
    /// A call this caller is refused, sent with the key or the secret in this header: its status and its words.
    /// </summary>
    private static async Task<(HttpStatusCode Status, string Message)> AskAsync(WebApplication app, HttpMethod method,
        string path, string header, string value)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(header, value);
        if (method == HttpMethod.Post) request.Content = JsonContent.Create(new SendMessageRequest("hi", null));
        using var answer = await app.GetTestClient().SendAsync(request);
        var error = await answer.Content.ReadFromJsonAsync<ApiError>();
        return (answer.StatusCode, error!.Error.Message);
    }
}
