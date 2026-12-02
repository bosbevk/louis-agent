namespace LouisAgent.Api.Endpoints.Routing;

/// <summary>
/// Who may call a route under <c>/v1</c> (ADR 0039): a route that marks nothing is <see cref="Key"/>. A host marks
/// its own routes as the API marks its own.
/// </summary>
public enum RouteAccess
{
    /// <summary>The agent's key, <c>Api:ApiKey</c>: what a route is until the code says otherwise.</summary>
    Key,

    /// <summary>
    /// Anyone: the probe, the prices and the rates, which hold nothing secret and which other hosts fetch without a
    /// key.
    /// </summary>
    Open,

    /// <summary>The admin portal's own key, checked by <c>AdminGate</c>, never by the agent's key gate.</summary>
    AdminKey,

    /// <summary>
    /// The agent's key and nothing else, never a signed-in person: the routes other hosts call, which act with no
    /// chat around them.
    /// </summary>
    HostKey,
}
