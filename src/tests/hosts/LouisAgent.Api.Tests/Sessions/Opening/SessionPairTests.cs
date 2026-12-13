using System.Net;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Hosting;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions.Opening;

/// <summary>
/// A chat names the model it runs on as a pair, a model word and an effort word: the host opens it on that pair's
/// profile, says so in its reply, keeps the pair it asked for, and brings it back on the same pair after a restart.
/// </summary>
public class SessionPairTests
{
    /// <summary>Half a pair, or an effort word that isn't one, is a 400 that names the effort words.</summary>
    [TestCase("qwen", null)]
    [TestCase(null, "off")]
    [TestCase("qwen", "max")]
    public async Task HalfAPair_OrAnUnknownEffort_IsRefused_NamingTheEffortWords(string? model, string? effort)
    {
        await using var app = await StartAsync(new InMemorySessionStore());

        using var response = await OpenAsync(app, model, effort);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("off, low, medium, high"));
    }

    /// <summary>A pair the host has opens on its profile's own engine, and the reply names the pair.</summary>
    [Test]
    public async Task ANamedPair_OpensOnItsProfile_AndTheReplySaysSo()
    {
        await using var app = await StartAsync(new InMemorySessionStore());

        var opened = await OpenedAsync(app, "qwen", "off");

        Assert.That((opened.Model, opened.Effort), Is.EqualTo(("qwen", "off")));
        Assert.That(Engines(app).Profiles, Has.Some.Contain("|llm:ollama"), "the local profile's own engine");
    }

    /// <summary>
    /// The host's own pair, named or not, opens on the instance's engine with no profile's name, yet the chat keeps
    /// the pair, so a later change of the host's own model can't quietly move it.
    /// </summary>
    [TestCase("haiku", "low")]
    [TestCase(null, null)]
    public async Task TheHostsOwnPair_OpensOnTheInstancesEngine_AndTheChatKeepsThePair(string? model, string? effort)
    {
        var store = new InMemorySessionStore();
        await using var app = await StartAsync(store);

        var opened = await OpenedAsync(app, model, effort);
        var kept = await store.LoadAsync(opened.SessionId);

        Assert.That((opened.Model, opened.Effort), Is.EqualTo(("haiku", "low")));
        Assert.That(Engines(app).Profiles, Has.None.Contain("|llm:"), "the instance's own engine");
        Assert.That(kept!.Session.Opening.Pair, Is.EqualTo(new ModelPair("haiku", ThinkingEffort.Low)));
    }

    /// <summary>
    /// A stored chat on a named pair comes back on that pair after a restart, on its profile's engine.
    /// </summary>
    [Test]
    public async Task AStoredChatOnANamedPair_ComesBackOnIt()
    {
        var store = new InMemorySessionStore();
        string id;
        await using (var before = await StartAsync(store))
            id = (await OpenedAsync(before, "qwen", "off")).SessionId;

        await using var after = await StartAsync(store);
        var read = await after.GetTestClient().GetFromJsonAsync<SessionReply>($"/v1/sessions/{id}",
            SessionJson.SnakeCase);

        Assert.That((read!.Model, read.Effort), Is.EqualTo(("qwen", "off")));
        Assert.That(Engines(after).Profiles, Has.Some.Contain("|llm:ollama"));
    }

    /// <summary>
    /// The API with no key, on haiku at low with qwen at off beside it, keeping its chats in this store.
    /// </summary>
    private static async Task<WebApplication> StartAsync(ISessionStore store)
    {
        var app = ApiTestHost.Build(llm: TestModels.HaikuAndQwen(),
            services: (builder, _) => builder.Services.AddSingleton(store));
        await app.StartAsync();
        return app;
    }

    /// <summary>Asks for a chat on these two words, either of them left out when none.</summary>
    private static async Task<HttpResponseMessage> OpenAsync(WebApplication app, string? model, string? effort)
    {
        var opening = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()], Model: model,
            Effort: effort);
        return await app.GetTestClient().PostAsJsonAsync("/v1/sessions", opening, SessionJson.SnakeCase);
    }

    /// <summary>Opens a chat on these two words and reads what it opened with.</summary>
    private static async Task<SessionCreatedReply> OpenedAsync(WebApplication app, string? model, string? effort)
    {
        using var response = await OpenAsync(app, model, effort);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
    }

    /// <summary>The engines the API has built so far.</summary>
    private static AgentEngineFactory Engines(WebApplication app) =>
        app.Services.GetRequiredService<AgentEngineFactory>();
}
