namespace LouisAgent.Acp.Protocol.Envelopes;

/// <summary>A JSON-RPC notification: a method and its parameters, with no id, since nothing answers it.</summary>
/// <param name="Jsonrpc">The protocol's version, always 2.0.</param>
/// <param name="Method">The notification's method, such as <c>session/update</c>.</param>
/// <param name="Params">Its parameters.</param>
internal sealed record JsonRpcNotification(string Jsonrpc, string Method, object Params);
