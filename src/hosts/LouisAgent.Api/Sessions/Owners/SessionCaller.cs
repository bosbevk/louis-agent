using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;

namespace LouisAgent.Api.Sessions.Owners;

/// <summary>
/// Who is calling a chat's route: the key, which reaches every chat; a signed-in person; or a visitor with the secret
/// their chat was given, if they sent it.
/// </summary>
/// <param name="Keyed">The call came with the agent's key.</param>
/// <param name="UserId">The signed-in person's id, read from the cookie's claims; none for anyone else.</param>
/// <param name="Secret">The chat's secret the call sent in its header; none when it sent none.</param>
public sealed record SessionCaller(bool Keyed, string? UserId = null, string? Secret = null)
{
    /// <summary>The operator, with the key: every chat answers to them.</summary>
    public static readonly SessionCaller Operator = new(true);

    /// <summary>Whether nobody vouches for them, neither the key nor a sign-in, as for a visitor.</summary>
    public bool IsAnonymous => !Keyed && UserId is null;

    /// <summary>
    /// What they may read of why a chat can't be opened: the reason itself with the key or a sign-in, and only these
    /// plain words for anyone else, since the reason names the host's settings and packs.
    /// </summary>
    internal string DescribeRefusal(string reason, ApiUserText plainly) =>
        IsAnonymous ? MessageText.Format(plainly) : reason;

    /// <summary>
    /// Who this request is, from the key gate's marks: the key's, else the person's it took, with the secret it sent.
    /// The gate marks no key beside a person the accounts know.
    /// </summary>
    public static SessionCaller Of(HttpContext context)
    {
        if (AgentKeyGate.IsKeyed(context)) return Operator;
        string? secret = context.Request.Headers[ApiHeaders.ChatSecret].FirstOrDefault();
        return new SessionCaller(false, SessionOpener.Of(context)?.UserId, secret);
    }

    /// <summary>The key, named by the setting that holds it, never by a person.</summary>
    private static readonly TurnPrincipal TheKey = new(PrincipalKind.SharedKey, ApiStartup.ApiKeyKey);

    /// <summary>
    /// Whom this request's work is for, from the key gate's marks alone: no one with the key check off, the account the
    /// gate took on the web's own call, with the key or without, else the key; the rights stay <see cref="Of"/>'s.
    /// A visitor the open door let in gets none here, since the engine's visitor turn names them.
    /// </summary>
    public static TurnPrincipal? PrincipalOf(HttpContext context)
    {
        if (AgentKeyGate.IsOpenMode(context)) return null;
        if (SessionOpener.Of(context) is { } person) return person.Principal;
        return AgentKeyGate.IsKeyed(context) ? TheKey : null;
    }
}
