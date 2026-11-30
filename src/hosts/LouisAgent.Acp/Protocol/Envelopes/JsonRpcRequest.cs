namespace LouisAgent.Acp.Protocol.Envelopes;

/// <summary>A JSON-RPC request the server sends Rider: a method, its parameters, and the id the reply names.</summary>
/// <param name="Jsonrpc">The protocol's version, always 2.0.</param>
/// <param name="Id">The id Rider's reply carries back.</param>
/// <param name="Method">The request's method, such as <c>session/request_permission</c>.</param>
/// <param name="Params">Its parameters.</param>
internal sealed record JsonRpcRequest(string Jsonrpc, string Id, string Method, object Params);
