using LouisAgent.Api.Sessions.Owners;
using System.Text.Json;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Facts;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Choices;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions.Facts;

/// <summary>
/// What a library outside the API may know of a chat: whether it is there, whether it's a visitor's, and the
/// tags it was opened with, asked by its id through one public seam, the sessions themselves staying the API's own.
/// </summary>
public class ChatFactsTests
{
    /// <summary>Opens a chat on the API with the key, as the request gives, and hands back its id.</summary>
    private static async Task<string> OpenAsync(HttpClient client, CreateSessionRequest opening)
    {
        using var opened = await client.PostAsJsonAsync("/v1/sessions", opening, SessionJson.SnakeCase);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("session_id").GetString()!;
    }

    /// <summary>A chat's facts are its own: its tags, and whether it is a visitor's, by the open door's tag.</summary>
    [Test]
    public async Task AChatsFacts_AreItsTags_AndWhetherItsAVisitors()
    {
        await using var app = ApiTestHost.Build();
        await app.StartAsync();
        var client = app.GetTestClient();
        var files = new List<string> { TestToolset.Files.Wire() };
        string owners = await OpenAsync(client, new CreateSessionRequest("fix:1", "run-1", null, files));
        string visitors = await OpenAsync(client, new CreateSessionRequest(null, null, OpenDoor.LedgerService, files));
        var chats = app.Services.GetRequiredService<IChatFacts>();

        var owner = await chats.FindAsync(owners, SessionCaller.Operator);
        var visitor = await chats.FindAsync(visitors, SessionCaller.Operator);

        Assert.Multiple(() =>
        {
            Assert.That((owner?.Tags.Task, owner?.Tags.Run, owner?.FromAVisitor),
                Is.EqualTo(("fix:1", "run-1", false)));
            Assert.That(visitor?.FromAVisitor, Is.True);
        });
    }

    /// <summary>
    /// A chat whose toolset was switched off since it opened can't open now, but it is still there: its facts are the
    /// ones it opened with.
    /// </summary>
    [Test]
    public async Task AChatWhoseToolsetIsOff_StillHasItsFacts()
    {
        var store = new InMemorySessionStore();
        var lantern = new SwitchedPack();
        await using var before = await StartAsync(store, lantern);
        var opening = new CreateSessionRequest("fix:1", "run-1", OpenDoor.LedgerService, [SwitchedPack.Name]);
        string id = await OpenAsync(before.GetTestClient(), opening);

        lantern.IsOff = true;
        await using var after = await StartAsync(store, lantern);
        var chats = after.Services.GetRequiredService<IChatFacts>();
        var facts = await chats.FindAsync(id, SessionCaller.Operator);

        var opened = new UsageTags("fix:1", "run-1", OpenDoor.LedgerService);
        Assert.That(facts, Is.EqualTo(new ChatFacts(id, true, opened)));
    }

    /// <summary>
    /// A chat's facts are only for a caller it answers to, held in memory or read from the store: a stranger gets
    /// none, as for a chat that never was.
    /// </summary>
    [Test]
    public async Task AStranger_GetsNoFacts_FromMemoryOrTheStore()
    {
        var store = new InMemorySessionStore();
        await using var before = await StartAsync(store);
        var opening = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()]);
        string id = await OpenAsync(before.GetTestClient(), opening);
        await using var after = await StartAsync(store);
        var stranger = new SessionCaller(false, "bob");

        var held = await before.Services.GetRequiredService<IChatFacts>().FindAsync(id, stranger);
        var stored = await after.Services.GetRequiredService<IChatFacts>().FindAsync(id, stranger);

        Assert.That((held, stored), Is.EqualTo(((ChatFacts?)null, (ChatFacts?)null)));
    }

    /// <summary>One run of the API over this store, with the pack a test switches beside its own.</summary>
    private static async Task<WebApplication> StartAsync(ISessionStore store, SwitchedPack? lantern = null)
    {
        var app = ApiTestHost.Build(morePacks: lantern is null ? null : [lantern.Pack],
            services: (builder, _) => builder.Services.AddSingleton(store));
        await app.StartAsync();
        return app;
    }

    /// <summary>A chat nobody opened, or one that is gone, has no facts.</summary>
    [Test]
    public async Task AChatThatIsntThere_HasNoFacts()
    {
        await using var app = ApiTestHost.Build();
        await app.StartAsync();

        var chats = app.Services.GetRequiredService<IChatFacts>();

        Assert.That(await chats.FindAsync("sess_nobody", SessionCaller.Operator), Is.Null);
    }
}
