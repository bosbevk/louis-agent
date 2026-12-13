using System.Net;
using System.Security.Claims;
using System.Text;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Logging;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions.Store;

/// <summary>
/// A stored chat whose pair this host no longer has is gone: every route that would bring it back answers 404 and
/// logs why, while its owner can still delete it, a stranger can't, and a chat asked for from it keeps its owner. A
/// chat whose stored words don't read back is gone the same way.
/// </summary>
/// <remarks>Not run beside other tests: the warning is read from the console, which every test shares.</remarks>
[NonParallelizable]
public class GoneChatTests
{
    private const string Key = "test-key";

    /// <summary>The header the test's own middleware reads the signed-in person from.</summary>
    private const string PersonHeader = "x-test-person";

    /// <summary>The id of a chat kept as a document of the <c>sessions</c> collection.</summary>
    private const string KeptId = "sess_kept";

    /// <summary>The owner's Delete answers what Delete answers today, and the stored chat is gone with it.</summary>
    [Test]
    public async Task TheOwnersDelete_RemovesTheStoredChat_AsDeleteAnswersToday()
    {
        var (store, id) = await StoredOnHaikuAtLowAsync();
        await using var app = await StartAsync(store, ThinkingEffort.Medium);

        using var deleted = await CallAsync(app, HttpMethod.Delete, $"/v1/sessions/{id}", "ann");
        var reply = await deleted.Content.ReadFromJsonAsync<SessionDeletedReply>(SessionJson.SnakeCase);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(reply, Is.EqualTo(new SessionDeletedReply(id, true)));
        Assert.That(await store.LoadAsync(id), Is.Null, "the stored record is gone");
    }

    /// <summary>A stranger's Delete is a 404 that removes nothing, and the owner can still delete it after.</summary>
    [Test]
    public async Task AStrangersDelete_Is404_AndRemovesNothing_TheOwnerStillCan()
    {
        var (store, id) = await StoredOnHaikuAtLowAsync();
        await using var app = await StartAsync(store, ThinkingEffort.Medium);

        using var strangers = await CallAsync(app, HttpMethod.Delete, $"/v1/sessions/{id}", "bob");
        bool stillKept = await store.LoadAsync(id) is not null;
        using var owners = await CallAsync(app, HttpMethod.Delete, $"/v1/sessions/{id}", "ann");

        Assert.That(strangers.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(stillKept, Is.True, "the stranger removed nothing");
        Assert.That(owners.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// Reading it, sending it a message, reading its work and cancelling it each answer its owner 404, and each logs
    /// one warning naming the chat and the pair it was stored on.
    /// </summary>
    [Test]
    public async Task EveryOtherRoute_Answers404_AndLogsOneWarningNamingTheChatAndItsPair()
    {
        var (store, id) = await StoredOnHaikuAtLowAsync();
        await using var app = await StartAsync(store, ThinkingEffort.Medium);
        (HttpMethod Method, string Path)[] routes =
        [
            (HttpMethod.Get, $"/v1/sessions/{id}"), (HttpMethod.Post, $"/v1/sessions/{id}/messages"),
            (HttpMethod.Get, $"/v1/sessions/{id}/work"), (HttpMethod.Post, $"/v1/sessions/{id}/cancel")
        ];

        var answers = new Dictionary<string, (HttpStatusCode Status, int Warnings)>();
        foreach (var (method, path) in routes)
        {
            var console = new StringWriter();
            HttpStatusCode status = await WhileReadingTheConsoleAsync(console,
                async () => (await CallAsync(app, method, path, "ann")).StatusCode);
            answers[$"{method} {path}"] =
                (status, CountOf(console.ToString(), $"Chat {id} was stored on haiku at low"));
        }

        Assert.That(answers.Values, Is.All.EqualTo((HttpStatusCode.NotFound, 1)), string.Join("; ", answers));
    }

    /// <summary>
    /// A chat asked for with the key from a gone chat takes that chat's owner, read from how it opened, so its owner
    /// reaches the new chat and a stranger doesn't.
    /// </summary>
    [Test]
    public async Task AChatAskedForFromAGoneChat_TakesItsOwner()
    {
        var (store, id) = await StoredOnHaikuAtLowAsync();
        await using var app = await StartAsync(store, ThinkingEffort.Medium);

        using var asked = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        var fromIt = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()], Parent: $"{id}#1");
        asked.Content = JsonContent.Create(fromIt, options: SessionJson.SnakeCase);
        asked.Headers.Add("x-api-key", Key);
        using var opened = await app.GetTestClient().SendAsync(asked);
        var child = (await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;

        using var owners = await CallAsync(app, HttpMethod.Get, $"/v1/sessions/{child.SessionId}", "ann");
        using var strangers = await CallAsync(app, HttpMethod.Get, $"/v1/sessions/{child.SessionId}", "bob");
        Assert.That((owners.StatusCode, strangers.StatusCode),
            Is.EqualTo((HttpStatusCode.OK, HttpStatusCode.NotFound)));
    }

    /// <summary>
    /// A chat whose stored pair or format doesn't read back answers its owner 404, and logs the part and the words
    /// the store holds for it.
    /// </summary>
    [TestCase("haiku", null, "claude", "model and effort 'haiku at '")]
    [TestCase("haiku", "hihg", "claude", "model and effort 'haiku at hihg'")]
    [TestCase(null, null, "xml", "format 'xml'")]
    public async Task AChatStoredInWordsThatDontRead_Answers404_AndLogsThePartAndItsWords(string? model,
        string? effort, string format, string named)
    {
        var store = await KeptAsync(document => document with
        {
            Model = model,
            Effort = effort,
            Format = format
        });
        await using var app = await StartAsync(store, ThinkingEffort.Low);
        var console = new StringWriter();

        HttpStatusCode status = await WhileReadingTheConsoleAsync(console,
            async () => (await CallAsync(app, HttpMethod.Get, $"/v1/sessions/{KeptId}", "ann")).StatusCode);

        Assert.That(status, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(console.ToString(), Does.Contain($"Chat {KeptId} was stored with {named}"));
    }

    /// <summary>A chat whose stored words don't read back can still be deleted by its owner.</summary>
    [Test]
    public async Task AChatStoredInWordsThatDontRead_ItsOwnerCanStillDelete()
    {
        var store = await KeptAsync(document => document with { Effort = "hihg" });
        await using var app = await StartAsync(store, ThinkingEffort.Low);

        using var deleted = await CallAsync(app, HttpMethod.Delete, $"/v1/sessions/{KeptId}", "ann");

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await store.LoadAsync(KeptId), Is.Null, "the stored record is gone");
    }

    /// <summary>A chat stored with neither pair word opens again on the host's own model.</summary>
    [Test]
    public async Task AChatStoredWithNeitherPairWord_OpensOnTheHostsModel()
    {
        var store = await KeptAsync(document => document with
        {
            Model = null,
            Effort = null
        });
        await using var app = await StartAsync(store, ThinkingEffort.Low);

        using var read = await CallAsync(app, HttpMethod.Get, $"/v1/sessions/{KeptId}", "ann");
        var reply = await read.Content.ReadFromJsonAsync<SessionReply>(SessionJson.SnakeCase);

        Assert.That((read.StatusCode, reply?.Model), Is.EqualTo((HttpStatusCode.OK, "haiku")));
    }

    /// <summary>
    /// A chat Ann opened on the files, kept as the <c>sessions</c> collection's document with this change, and read
    /// back into a store a host reads.
    /// </summary>
    private static async Task<InMemorySessionStore> KeptAsync(Func<SessionDocument, SessionDocument> change)
    {
        var opening = new SessionRequest([TestToolset.Files.Wire()], Owner: ChatOwner.Person("ann"));
        var document = change(SessionDocument.Of(new StoredSession(KeptId, opening, DateTimeOffset.UtcNow, "Help.")));

        var store = new InMemorySessionStore();
        await store.SaveOpeningAsync(document.ToStored());
        return store;
    }

    /// <summary>
    /// A chat Ann opened on a host that runs haiku at low, kept in a store a later host reads, and its id.
    /// </summary>
    private static async Task<(InMemorySessionStore Store, string Id)> StoredOnHaikuAtLowAsync()
    {
        var store = new InMemorySessionStore();
        await using var before = await StartAsync(store, ThinkingEffort.Low);
        using var request = As("ann", new HttpRequestMessage(HttpMethod.Post, "/v1/sessions"));
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await before.GetTestClient().SendAsync(request);
        response.EnsureSuccessStatusCode();
        var opened = (await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
        return (store, opened.SessionId);
    }

    /// <summary>
    /// The API behind the key, running haiku at this effort, people signed in, its chats in this store.
    /// </summary>
    private static async Task<WebApplication> StartAsync(ISessionStore store, ThinkingEffort haiku)
    {
        var app = ApiTestHost.Build(Key, llm: TestModels.HaikuAndQwen(haiku), beforeTheGate: PlayThePerson,
            services: (builder, _) => builder.Services.AddSingleton(store));
        await app.StartAsync();
        return app;
    }

    /// <summary>A route's call as this person, a message's text as its body when it takes one.</summary>
    private static async Task<HttpResponseMessage> CallAsync(WebApplication app, HttpMethod method, string path,
        string person)
    {
        using var request = As(person, new HttpRequestMessage(method, path));
        if (method == HttpMethod.Post)
            request.Content = new StringContent("""{ "text": "hi" }""", Encoding.UTF8, "application/json");
        return await app.GetTestClient().SendAsync(request);
    }

    /// <summary>
    /// Does the work with the console's lines written to this writer, as a fresh logging setup reads it.
    /// </summary>
    private static async Task<T> WhileReadingTheConsoleAsync<T>(StringWriter console, Func<Task<T>> work)
    {
        var original = Console.Error;
        Console.SetError(console);
        try
        {
            AgentLogging.Configure(null);
            return await work();
        }
        finally
        {
            Console.SetError(original);
            AgentLogging.Configure(null);
        }
    }

    /// <summary>How many times the words stand in the text.</summary>
    private static int CountOf(string text, string words) => text.Split(words).Length - 1;

    /// <summary>Puts the person the request names in its header on it, as the accounts' cookie would.</summary>
    private static void PlayThePerson(IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Headers[PersonHeader].FirstOrDefault() is { } person)
                context.User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)], "cookie"));
            return next(context);
        });

    /// <summary>A request as the web app sends it for a signed-in person.</summary>
    private static HttpRequestMessage As(string person, HttpRequestMessage request)
    {
        request.Headers.Add(PersonHeader, person);
        request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
        return request;
    }
}
