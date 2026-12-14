using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Api.Config;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Tests.Audit;

/// <summary>
/// The API's record for a visitor the open door let in, in their own chat and in the agent their chat asks, which the
/// door lists too: every line of both chats names a visitor by the day's tag the door made for them, or by none on a
/// door with no salt, and every value they sent is hashed under the key made for the process, never the host's lasting
/// one. A visitor answers nothing, so no ask is proved here.
/// </summary>
/// <param name="salted">Whether the door tags its visitors' days.</param>
/// <param name="route">Whether the visitor's chat calls the desk's tools, or asks the desk's agent to.</param>
[TestFixture(true, VisitorRoute.OwnChat)]
[TestFixture(false, VisitorRoute.OwnChat)]
[TestFixture(true, VisitorRoute.AgentAsk)]
[TestFixture(false, VisitorRoute.AgentAsk)]
public class ApiVisitorAuditCoverageTests(bool salted, ApiVisitorAuditCoverageTests.VisitorRoute route)
    : HostAuditContract
{
    /// <summary>Where the desk's tools are called for the visitor.</summary>
    public enum VisitorRoute
    {
        /// <summary>In the visitor's own chat, with the desk's agent.</summary>
        OwnChat,

        /// <summary>In the desk's agent, asked by the agent at the front the visitor talks to.</summary>
        AgentAsk,
    }

    /// <summary>The host's lasting hash key, which no value of a visitor's goes under.</summary>
    private static readonly string LastingKey = Convert.ToBase64String(new byte[32]);

    /// <summary>The API this test drives, started at its first call.</summary>
    private AuditedApi? _api;

    /// <summary>The visitor's chat, opened at the first call and kept for the test.</summary>
    private AuditedApi.Chat? _chat;

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => _api?.Lines ?? [];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal => new(PrincipalKind.Visitor, VisitorsTag());

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority { get; } =
        AuditAuthority.OfPolicy(nameof(AskBeforeDestructive));

    /// <inheritdoc />
    protected override Task CallAReadAsync() => SayAsync(Read);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => SayAsync(QuietEffect);

    /// <summary>Every call in a visitor's turn keeps its values hashed under the process's key.</summary>
    [Test]
    public async Task EveryCall_HashesItsValues_UnderTheProcessKey()
    {
        await CallAReadAsync();
        await CallAQuietEffectAsync();

        var keys = Lines.OfType<AuditEvent.ToolCall>().Select(line => line.HashKeyId).ToList();
        Assert.That(keys, Is.Not.Empty.And.All.EqualTo(AuditHashKey.Process.Id));
    }

    /// <summary>
    /// The host's lasting key is in force in this setup: a call of the key's own, in the same host, is hashed under
    /// it, so the visitor's values being under the process's key is the visitor's rule and not the setup's lack.
    /// </summary>
    [Test]
    public async Task TheLastingKey_IsInForce_ForTheKeysOwnCall_OnTheSameHost()
    {
        await CallAReadAsync();
        var keyed = await _api!.OpenAsync(AuditedApi.Caller.Key,
            new CreateSessionRequest(null, null, null, [HostAuditTools.ToolsetName]));
        await _api.SayAsync(AuditedApi.Caller.Key, keyed, Read);

        var keys = Lines.OfType<AuditEvent.ToolCall>().Where(line => line.Attribution.Principal == AuditedApi.TheKey)
            .Select(line => line.HashKeyId).ToList();
        string lastingId = AuditHashKey.Of(new AgentOptions { AuditHashKey = LastingKey }).Id;
        Assert.That(keys, Is.Not.Empty.And.All.EqualTo(lastingId));
    }

    /// <summary>Stops the API the test started.</summary>
    [TearDown]
    public async Task StopTheApiAsync()
    {
        if (_api is not null) await _api.DisposeAsync();
    }

    /// <summary>
    /// Has the visitor tell their chat which of the desk's tools to call, or to ask the desk's agent to, opening the
    /// API and the chat on the first.
    /// </summary>
    private async Task SayAsync(string tool)
    {
        bool asks = route == VisitorRoute.AgentAsk;
        string identity = asks ? AuditedApi.Front.Name : DeskModel.DeskAgent;
        // The door lists every agent the visitor's agent asks, as a site's door does, so the asked chat counts toward
        // the visitor's day too.
        var door = new OpenDoorOptions
        {
            Identities = asks ? [identity, DeskModel.DeskAgent] : [identity],
            SessionsPerDay = 10,
            VisitorSalt = salted ? "coverage-salt" : null
        };
        _api ??= await AuditedApi.StartAsync(door: door, asksAgents: asks, hashKey: LastingKey);
        _chat ??= await _api.OpenAsync(AuditedApi.Caller.Nobody,
            new CreateSessionRequest(null, null, null, Identity: identity));
        await _api.SayAsync(AuditedApi.Caller.Nobody, _chat, asks ? DeskModel.AskingFor(tool) : tool);
    }

    /// <summary>The day's tag the door made for the visitor, which a salted door always makes, and no other does.</summary>
    private string? VisitorsTag()
    {
        string? tag = _api!.Door.VisitorTagOfSession(_chat!.Id);
        Assert.That(tag, salted ? Is.Not.Null : Is.Null, "the door's tag for the visitor");
        return tag;
    }
}
