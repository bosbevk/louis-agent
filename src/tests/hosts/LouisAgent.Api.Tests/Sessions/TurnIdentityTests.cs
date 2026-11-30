using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Api.Sessions;
using LouisAgent.Composition.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// A session knows its identity and whether it is a demonstration, and
/// each of its turns runs as that identity, so a tool in the turn (the leads pack's) can tell a demonstration's
/// booking from a real one.
/// </summary>
public class TurnIdentityTests
{
    /// <summary>A showroom business: a demonstration, on one of the test agent's voices.</summary>
    private static readonly FakeIdentity Shop = new("shop", voice: TestAgent.OtherVoice, demonstration: true);

    /// <summary>A session opened as a demonstration identity keeps it, and says it's a demonstration.</summary>
    [Test]
    public async Task ASession_KnowsItsIdentity_AndThatItIsADemonstration()
    {
        await using var app = ApiTestHost.Build(moreIdentities: [Shop]);
        await app.StartAsync();

        var asking = new CreateSessionRequest(null, null, null, Identity: "shop");
        using var opened = await app.GetTestClient().PostAsJsonAsync("/v1/sessions", asking, SessionJson.SnakeCase);
        string id = JsonDocument.Parse(await opened.Content.ReadAsStringAsync()).RootElement
            .GetProperty("session_id").GetString()!;

        Assert.That(app.Services.GetRequiredService<AgentSessions>().Get(id)!.Who,
            Is.EqualTo(new TurnIdentity("shop", true)));
    }

    /// <summary>A turn runs as its session's identity: the model's request, inside the turn, sees it.</summary>
    [Test]
    public async Task ATurn_RunsAsItsSessionsIdentity()
    {
        TurnIdentity? seen = null;
        var model = new FakeChatClient(_ =>
        {
            seen = TurnIdentity.Current;
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hello."));
        });
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent())
            .WithToolsets([]).WithUsage(new ListUsageSink()).Build();
        var session = new AgentSession("sess_who", engine, [], 0, UsageTags.None,
            who: new TurnIdentity("shop", true));
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        await foreach (var _ in TurnStream.StreamTurnAsync(engine, session, "Hi", turn))
        {
        }

        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(new TurnIdentity("shop", true)));
            Assert.That(TurnIdentity.Current, Is.Null, "only for the turn");
        });
    }
}
