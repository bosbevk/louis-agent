using System.Text.Json;

namespace LouisAgent.Acp.Rider.Mcp;

/// <summary>
/// How the calls to Rider's MCP server are written and its answers read: camelCase, as MCP's JSON-RPC is.
/// </summary>
public static class RiderMcpJson
{
    /// <summary>The one options object for this wire.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
