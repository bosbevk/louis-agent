namespace LouisAgent.Acp.Protocol.Envelopes;

/// <summary>A failure's JSON-RPC code, and its message.</summary>
/// <param name="Code">The JSON-RPC error code.</param>
/// <param name="Message">What went wrong, said for the client.</param>
internal sealed record JsonRpcFailure(int Code, string Message);
