using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Tests.Audit;

/// <summary>
/// The API's record when one chat is worked by two callers: a signed-in person opens it, asks and goes on, while the
/// key answers. Each answer's line names whoever gave it, and the calls a go-on runs name whoever asked it to go on.
/// </summary>
public class ApiGoOnAuditCoverageTests : AskingHostAuditContract
{
    /// <summary>The API this test drives, started at its first call.</summary>
    private AuditedApi? _api;

    /// <summary>The signed-in person's chat, opened at the first call and kept for the test.</summary>
    private AuditedApi.Chat? _chat;

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => _api?.Lines ?? [];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal => AuditedApi.Ann;

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedAnswerer => AuditedApi.TheKey;

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority { get; } =
        AuditAuthority.OfPolicy(nameof(AskBeforeDestructive));

    /// <inheritdoc />
    protected override Task CallAReadAsync() => SayAsync(Read);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => SayAsync(QuietEffect);

    /// <inheritdoc />
    protected override async Task CallAnAskedEffectAsync(bool approve)
    {
        await SayAsync(AskedEffect);
        var (chat, request) = _api!.LastAsked();
        await _api.AnswerAsync(AuditedApi.Caller.Key, chat, request, approve);
        await _api.GoOnAsync(AuditedApi.Caller.SignedIn, chat);
    }

    /// <summary>
    /// The person asks and answers, and the key goes on: the ask and the answer name the person, and the call the
    /// go-on runs names the key.
    /// </summary>
    [Test]
    public async Task TheCallsAGoOnRuns_NameWhoeverWentOn()
    {
        await SayAsync(AskedEffect);
        var (chat, request) = _api!.LastAsked();
        await _api.AnswerAsync(AuditedApi.Caller.SignedIn, chat, request, approve: true);
        await _api.GoOnAsync(AuditedApi.Caller.Key, chat);

        Assert.Multiple(() =>
        {
            Assert.That(DecisionsAbout(AskedEffect).Select(line => (line.Decided, line.Attribution.Principal)),
                Is.EqualTo(new[] { (DecisionKind.Asked, AuditedApi.Ann), (DecisionKind.Approved, AuditedApi.Ann) }));
            Assert.That(CallLinesOf(AskedEffect).Select(line => line.Attribution.Principal),
                Is.EqualTo(new[] { AuditedApi.TheKey, AuditedApi.TheKey }));
        });
    }

    /// <summary>Stops the API the test started.</summary>
    [TearDown]
    public async Task StopTheApiAsync()
    {
        if (_api is not null) await _api.DisposeAsync();
    }

    /// <summary>
    /// Has the signed-in person tell the chat which of the desk's tools to call, opening the API and the chat on the
    /// first.
    /// </summary>
    private async Task SayAsync(string tool)
    {
        _api ??= await AuditedApi.StartAsync();
        _chat ??= await _api.OpenAsync(AuditedApi.Caller.SignedIn,
            new CreateSessionRequest(null, null, null, [HostAuditTools.ToolsetName]));
        await _api.SayAsync(AuditedApi.Caller.SignedIn, _chat, tool);
    }
}
