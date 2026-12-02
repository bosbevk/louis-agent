namespace LouisAgent.Acp.Rider.Mcp.Requests;

/// <summary>One JSON-RPC call to Rider's MCP server: which call, its number, and what it carries.</summary>
public sealed record McpRequest<TParams>(int Id, string Method, TParams Params)
{
    /// <summary>The JSON-RPC version every call names.</summary>
    public string Jsonrpc { get; init; } = "2.0";
}
