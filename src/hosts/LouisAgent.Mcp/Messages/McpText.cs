using System.ComponentModel;

namespace LouisAgent.Mcp.Messages;

/// <summary>
/// What the MCP server answers of its own to a request it turns away: why it did.
/// </summary>
public enum McpText
{
    [Description("Missing or invalid API key (x-api-key or Authorization: Bearer).")]
    InvalidApiKey,

    [Description("This server takes no calls from a web page on another site.")]
    ForeignOrigin,
}
