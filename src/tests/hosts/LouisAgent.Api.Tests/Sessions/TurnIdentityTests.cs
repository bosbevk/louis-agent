using LouisAgent.Api.Config.Limits;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.SubSessions;
using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Owners;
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

    /// <summary>How a session was opened, for whether its turns may ask agents off the host's default pair.</summary>
    public enum Opened
    {
        ByAPerson,
        ByAVisitor,
        UnderAPersonsChat,
        MarkedHeld,
        ByTheKey,
        InAnOperatorsRun
    }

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
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([]).WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared).Build();
        var session = new AgentSession("sess_who", engine, [], 0, UsageTags.None,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits(),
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

    /// <summary>
    /// A session the visitor's door opened runs its turns as a visitor's, held to the default, and so does one opened
    /// under it by another agent, since it carries its parent's tag; an owner's doesn't. The marks come from how the
    /// session was opened.
    /// </summary>
    [TestCase(OpenDoor.LedgerService, 0, true)]
    [TestCase(OpenDoor.LedgerService, 1, true)]
    [TestCase(null, 0, false)]
    [TestCase("eval", 1, false)]
    public void ASessionsTurns_AreAVisitors_OnlyWhenTheDoorOpenedIt(string? service, int depth, bool visitor)
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([]).WithAudit(InMemoryAuditSink.Shared).Build();
        var tags = new UsageTags(null, null, service);

        var session = new AgentSession("sess_who", engine, [], depth, tags,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits(), who: new TurnIdentity("shop", true));

        Assert.That(session.Who, Is.EqualTo(new TurnIdentity("shop", true)
        {
            IsVisitor = visitor,
            HeldToTheDefault = visitor
        }));
    }

    /// <summary>
    /// A session the door opened still runs as a visitor's when it names no identity, so the mark never rests on one;
    /// it has no identity's name to give, and an owner's session with none has no turn identity at all.
    /// </summary>
    [TestCase(OpenDoor.LedgerService, true)]
    [TestCase(null, false)]
    public void ASessionWithNoIdentity_IsAVisitorsOnlyWhenTheDoorOpenedIt(string? service, bool visitor)
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([]).WithAudit(InMemoryAuditSink.Shared).Build();

        var session = new AgentSession("sess_none", engine, [], 0, new UsageTags(null, null, service),
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());

        Assert.Multiple(() =>
        {
            Assert.That(session.Who?.IsVisitor ?? false, Is.EqualTo(visitor));
            Assert.That(session.Identity, Is.Null);
        });
    }

    /// <summary>
    /// A session that may not leave the host's default pair runs its turns held to it, with or without an identity: a
    /// person's, a visitor's, one asked for from a person's chat and one opened held. The key's own and an operator's
    /// run aren't held.
    /// </summary>
    [TestCase(Opened.ByAPerson, true)]
    [TestCase(Opened.ByAVisitor, true)]
    [TestCase(Opened.UnderAPersonsChat, true)]
    [TestCase(Opened.MarkedHeld, true)]
    [TestCase(Opened.ByTheKey, false)]
    [TestCase(Opened.InAnOperatorsRun, false)]
    public async Task ASessionsTurns_AreHeldToTheDefault_OnlyWhenItMayNotLeaveIt(Opened opened, bool held)
    {
        var session = await AgentSessionsTests.Sessions().CreateAsync(RequestFor(opened));

        Assert.That(session.Who?.HeldToTheDefault ?? false, Is.EqualTo(held));
    }

    /// <summary>What the session is asked to open with, as the host passes it on for each way of opening.</summary>
    private static SessionRequest RequestFor(Opened opened) =>
        opened switch
        {
            Opened.ByAPerson => new SessionRequest(Opener: new SessionOpener("ann", "acme"),
                Owner: ChatOwner.Person("ann")),
            Opened.ByAVisitor => new SessionRequest(Tags: new UsageTags(null, null, OpenDoor.LedgerService),
                Owner: ChatOwner.Visitor(out _)),
            Opened.UnderAPersonsChat => new SessionRequest(Tags: new UsageTags(null, null, null, "sess_ann#1"),
                Depth: 1, Role: TestAgent.Researcher, Owner: ChatOwner.Person("ann")),
            Opened.MarkedHeld => new SessionRequest { DefaultPairOnly = true },
            Opened.ByTheKey => new SessionRequest(),
            Opened.InAnOperatorsRun => new SessionRequest(Tags: new UsageTags("task_1", "eval_1", null)),
            _ => throw new ArgumentOutOfRangeException(nameof(opened), opened, null)
        };
}
