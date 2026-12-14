using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Tests.Audit;

/// <summary>
/// The API's record through its routes, for each caller its key gate lets into a chat of their own: the key, a
/// signed-in person on the web's own call, both on one request, and anyone with the key check off. Every line of their
/// turns, and of the answers they give, names the key by its setting, the person by their account when they came, and
/// no one with the check off.
/// </summary>
/// <param name="route">Who calls, as the key gate lets them in.</param>
[TestFixture(Route.Key)]
[TestFixture(Route.SignedIn)]
[TestFixture(Route.KeyAndSignedIn)]
[TestFixture(Route.KeyCheckOff)]
public class ApiAuditCoverageTests(ApiAuditCoverageTests.Route route) : AskingHostAuditContract
{
    /// <summary>Who calls the chat's routes, and how the key gate lets them in.</summary>
    public enum Route
    {
        /// <summary>The API's key.</summary>
        Key,

        /// <summary>A signed-in person, on the web's own call.</summary>
        SignedIn,

        /// <summary>The key and a signed-in person's cookie on the web's own call, on one request.</summary>
        KeyAndSignedIn,

        /// <summary>Anyone at all, with the API's key check off on purpose.</summary>
        KeyCheckOff,
    }

    /// <summary>The API this test drives, started at its first call.</summary>
    private AuditedApi? _api;

    /// <summary>The caller's chat, opened at the first call and kept for the test.</summary>
    private AuditedApi.Chat? _chat;

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => _api?.Lines ?? [];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal =>
        route switch
        {
            Route.Key => AuditedApi.TheKey,
            Route.KeyCheckOff => AuditPrincipal.Unattributed,
            _ => AuditedApi.Ann,
        };

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority { get; } =
        AuditAuthority.OfPolicy(nameof(AskBeforeDestructive));

    /// <summary>What the caller's requests present.</summary>
    private AuditedApi.Caller Caller =>
        route switch
        {
            Route.Key => AuditedApi.Caller.Key,
            Route.SignedIn => AuditedApi.Caller.SignedIn,
            Route.KeyAndSignedIn => AuditedApi.Caller.KeyAndSignedIn,
            _ => AuditedApi.Caller.Nobody,
        };

    /// <inheritdoc />
    protected override Task CallAReadAsync() => SayAsync(Read);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => SayAsync(QuietEffect);

    /// <inheritdoc />
    protected override async Task CallAnAskedEffectAsync(bool approve)
    {
        await SayAsync(AskedEffect);
        var (chat, request) = _api!.LastAsked();
        await _api.AnswerAsync(Caller, chat, request, approve);
        await _api.GoOnAsync(Caller, chat);
    }

    /// <summary>Stops the API the test started.</summary>
    [TearDown]
    public async Task StopTheApiAsync()
    {
        if (_api is not null) await _api.DisposeAsync();
    }

    /// <summary>
    /// Has the caller tell the chat which of the desk's tools to call, opening the API and the chat on the first.
    /// </summary>
    private async Task SayAsync(string tool)
    {
        _api ??= await AuditedApi.StartAsync(keyCheckOff: route == Route.KeyCheckOff);
        _chat ??= await _api.OpenAsync(Caller,
            new CreateSessionRequest(null, null, null, [HostAuditTools.ToolsetName]));
        await _api.SayAsync(Caller, _chat, tool);
    }
}
