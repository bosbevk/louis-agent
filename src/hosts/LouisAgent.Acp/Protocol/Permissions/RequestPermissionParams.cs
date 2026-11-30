namespace LouisAgent.Acp.Protocol.Permissions;

/// <summary>
/// The parameters of <c>session/request_permission</c>: which session, which call, and the choices offered.
/// </summary>
/// <param name="SessionId">The session the call belongs to.</param>
/// <param name="ToolCall">The call asked about.</param>
/// <param name="Options">The choices, in the order Rider shows them.</param>
/// <seealso href="https://agentclientprotocol.com/protocol/tool-calls">ACP: tool calls, requesting permission</seealso>
internal sealed record RequestPermissionParams(
    string SessionId,
    PermissionToolCall ToolCall,
    IReadOnlyList<PermissionOption> Options)
{
    /// <summary>The method this request is sent as.</summary>
    public const string Method = "session/request_permission";
}
