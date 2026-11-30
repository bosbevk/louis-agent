
using System.ComponentModel;
using LouisAgent.Composition.Messages;
using LouisAgent.Mcp.Messages.Holes;

namespace LouisAgent.Mcp.Messages;
/// <summary>The MCP server's log lines; written to stderr, never stdout, which carries the protocol.</summary>
public enum McpLogMessage
{
    [Description("AGENT_AUTH=off: no MCP_API_KEY (or AGENT_API_KEY), so the MCP HTTP endpoint accepts unauthenticated requests, on purpose. Only expose it on localhost or behind your own auth.")]
    NoApiKey,

    [Description("Tool name '{Name}' is already published; skipping.")]
    [Holes(typeof(ToolNameTakenHoles))]
    ToolNameTaken,
}
