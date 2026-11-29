using System.Text.Json;

namespace LouisAgent.Acp.Protocol.Envelopes;

/// <summary>A JSON-RPC reply that carries a result, for the request whose id it names.</summary>
/// <param name="Jsonrpc">The protocol's version, always 2.0.</param>
/// <param name="Id">The request it answers.</param>
/// <param name="Result">What the request gave.</param>
internal sealed record JsonRpcResult(string Jsonrpc, JsonElement? Id, object Result);
