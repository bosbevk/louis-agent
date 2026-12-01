using LouisAgent.Composition.Guardrails.Messages;
using LouisAgent.Composition.Guardrails.Messages.Holes;
using LouisAgent.Composition.Messages;
using System.Security.Cryptography;
using System.Text;
using LouisAgent.Choices;
using LouisAgent.Core.Config;
using LouisAgent.Core.Messages;

namespace LouisAgent.Core.Guardrails.Auth;

/// <summary>
/// The rule for a host that serves the agent's tools over the network (the API; the MCP server over HTTP): it fails
/// closed, refusing to start without a key unless its <c>Auth</c> setting is <c>off</c> on purpose, and a key that is
/// set is always checked. Pure, so it is tested without a web host: a host hands it the two header values.
/// </summary>
public static class HostAuth
{
    /// <summary>The names a "supported" message lists, from the enum itself (ADR 0024).</summary>
    public static IReadOnlyList<string> SupportedModes { get; } = SettingChoice.Names<AuthMode>();

    /// <summary>
    /// The key a host checks: the first candidate that isn't blank, trimmed, else null. "Set but empty" (a bare
    /// <c>Mcp__ApiKey=</c> in an env file) is not a key, so a fallback (<c>Api:ApiKey</c>) still counts; <c>??</c>
    /// alone falls back only from null, which would leave a fail-open path.
    /// </summary>
    public static string? Key(params string?[] candidates) =>
        candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))?.Trim();

    /// <summary>
    /// An <c>Auth</c> setting, parsed once where it enters: unset is <see cref="AuthMode.Required"/>; anything unknown
    /// stops start-up.
    /// </summary>
    public static AuthMode Mode(string? setting)
    {
        var unknown = new UnknownAuthModeHoles(setting?.Trim(), string.Join(" or ", SupportedModes));
        if (!SettingChoice.TryParse(setting, out AuthMode? mode))
            throw new ArgumentException(MessageText.Format(GuardrailErrorMessage.UnknownAuthMode, unknown));
        return mode ?? AuthMode.Required;
    }

    /// <summary>
    /// What start-up does: a key set is always <see cref="HostAuthDecision.Start"/>; none is a refusal unless the mode
    /// is off.
    /// </summary>
    public static HostAuthDecision AtStartup(AuthMode mode, string? key)
    {
        if (!string.IsNullOrWhiteSpace(key)) return HostAuthDecision.Start;
        return mode == AuthMode.Off ? HostAuthDecision.StartOpen : HostAuthDecision.Refuse;
    }

    private const string BearerPrefix = "Bearer ";

    /// <summary>
    /// Whether a request presents the key: <c>x-api-key</c>, else <c>Authorization</c> with a leading <c>Bearer </c>
    /// taken off. Compared in fixed time, so a wrong key reveals nothing by timing.
    /// </summary>
    public static bool HasKey(string? apiKeyHeader, string? authorization, string expected)
    {
        string presented = apiKeyHeader ?? WithoutBearer(authorization) ?? string.Empty;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(presented),
            Encoding.UTF8.GetBytes(expected));
    }

    /// <summary>
    /// The Authorization header's value with a leading <c>Bearer </c> taken off; a bare key passes as it is.
    /// </summary>
    private static string? WithoutBearer(string? authorization) =>
        authorization is { } auth && auth.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase)
            ? auth[BearerPrefix.Length..]
            : authorization;

    /// <summary>
    /// The header a browser app sends with every call, so a cookie counts only on a call it made itself.
    /// </summary>
    public const string RequestedWithHeader = "X-Requested-With";

    /// <summary>
    /// The value that header carries: the framework's web, the one app that signs in with the cookie.
    /// </summary>
    public const string RequestedWithWeb = "LouisAgent.Web";

    /// <summary>
    /// Whether a signed-in person counts in place of the key: the cookie has named them, and the call carries the
    /// header a cross-site form can't send, since a browser adds one only to a call the app's own script made.
    /// </summary>
    public static bool IsSignedIn(bool authenticated, string? requestedWith) =>
        authenticated && string.Equals(requestedWith?.Trim(), RequestedWithWeb, StringComparison.OrdinalIgnoreCase);
}
