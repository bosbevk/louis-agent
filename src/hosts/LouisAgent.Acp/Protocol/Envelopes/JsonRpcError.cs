using System.Text.Json;

namespace LouisAgent.Acp.Protocol.Envelopes;

/// <summary>A JSON-RPC reply that says a request failed, and why.</summary>
/// <param name="Jsonrpc">The protocol's version, always 2.0.</param>
/// <param name="Id">The request it answers; none for a line that couldn't be read.</param>
/// <param name="Error">The failure's code and message.</param>
internal sealed record JsonRpcError(string Jsonrpc, JsonElement? Id, JsonRpcFailure Error);
