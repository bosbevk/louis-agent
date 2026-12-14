using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Config;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Tests.Audit;

/// <summary>
/// The API's record when the operator's chat asks another agent of this API, over <c>PeerKeys:self</c>: the asked
/// agent's chat arrives with the key, so every line of the ask and of the asked agent's work names the key, and the
/// asked chat's parent joins it to the turn that asked. The key reaches the asked chat too, so its asks are answered
/// on its own routes, and their lines name the key. A visitor's ask through a door that doesn't list the asked agent
/// is held here too, as the limit it is.
/// </summary>
public class ApiAgentAskAuditCoverageTests : AskingHostAuditContract
{
    /// <summary>The API this test drives, started at its first call.</summary>
    private AuditedApi? _api;

    /// <summary>The operator's chat with the agent at the front, opened at the first call and kept for the test.</summary>
    private AuditedApi.Chat? _chat;

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => _api?.Lines ?? [];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal => AuditedApi.TheKey;

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority { get; } =
        AuditAuthority.OfPolicy(nameof(AskBeforeDestructive));

    /// <inheritdoc />
    protected override Task CallAReadAsync() => AskAsync(Read);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => AskAsync(QuietEffect);

    /// <inheritdoc />
    protected override async Task CallAnAskedEffectAsync(bool approve)
    {
        await AskAsync(AskedEffect);
        var (asked, request) = _api!.LastAsked();
        await _api.AnswerAsync(AuditedApi.Caller.Key, asked, request, approve);
        await _api.GoOnAsync(AuditedApi.Caller.Key, asked);
    }

    /// <summary>The asked agent's call runs in a chat of its own, whose parent is the turn that asked.</summary>
    [Test]
    public async Task TheAskedChat_IsJoinedToTheTurnThatAsked()
    {
        await AskAsync(Read);

        var ask = CallLinesOf(nameof(AskAgentTools.AskAgent)).LastOrDefault();
        var read = CallLinesOf(Read).SingleOrDefault();
        Assert.That(read?.Session, Is.Not.Null.And.Not.EqualTo(ask?.Session), "the asked call's own chat");
        Assert.That(_api!.Held(read!.Session!).Tags.Parent, Is.EqualTo($"{ask?.Session}#{ask?.Turn}"));
    }

    /// <summary>
    /// A visitor's ask through a salted door that lists only the agent at the front: the door never counts the asked
    /// chat, so the ask's lines name the visitor by their day's tag and the asked agent's name a visitor with none.
    /// </summary>
    [Test]
    public async Task AVisitorsAsk_OfAnAgentTheDoorDoesntList_NamesNoDayInTheAskedChat()
    {
        var door = new OpenDoorOptions
        {
            Identities = [AuditedApi.Front.Name],
            SessionsPerDay = 10,
            VisitorSalt = "coverage-salt"
        };
        _api = await AuditedApi.StartAsync(door: door, asksAgents: true);
        var visitor = await _api.OpenAsync(AuditedApi.Caller.Nobody,
            new CreateSessionRequest(null, null, null, Identity: AuditedApi.Front.Name));
        await _api.SayAsync(AuditedApi.Caller.Nobody, visitor, DeskModel.AskingFor(Read));

        string? tag = _api.Door.VisitorTagOfSession(visitor.Id);
        Assert.Multiple(() =>
        {
            Assert.That(tag, Is.Not.Null, "the visitor's day tag");
            Assert.That(CallLinesOf(nameof(AskAgentTools.AskAgent)).Select(line => line.Attribution.Principal),
                Is.Not.Empty.And.All.EqualTo(new AuditPrincipal(PrincipalKind.Visitor, tag)));
            Assert.That(CallLinesOf(Read).Select(line => line.Attribution.Principal),
                Is.Not.Empty.And.All.EqualTo(new AuditPrincipal(PrincipalKind.Visitor, null)));
        });
    }

    /// <summary>Stops the API the test started.</summary>
    [TearDown]
    public async Task StopTheApiAsync()
    {
        if (_api is not null) await _api.DisposeAsync();
    }

    /// <summary>
    /// Has the operator's chat ask the desk's agent to call one of the desk's tools, opening the API and the chat on
    /// the first.
    /// </summary>
    private async Task AskAsync(string tool)
    {
        _api ??= await AuditedApi.StartAsync(asksAgents: true);
        _chat ??= await _api.OpenAsync(AuditedApi.Caller.Key,
            new CreateSessionRequest(null, null, null, [CoreToolset.Agents.Wire()], Identity: AuditedApi.Front.Name));
        await _api.SayAsync(AuditedApi.Caller.Key, _chat, DeskModel.AskingFor(tool));
    }
}
