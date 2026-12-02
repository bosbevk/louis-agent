
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Mcp.Messages.Holes;

namespace LouisAgent.Mcp.Messages;
/// <summary>The MCP server's log lines; written to stderr, never stdout, which carries the protocol.</summary>
public enum McpLogMessage
{
    [Description("""
                 Mcp:Auth is Off and Mcp:ApiKey is unset, so the MCP HTTP endpoint accepts unauthenticated requests, on purpose. Only expose it on localhost or behind your own auth.
                 """)]
    NoApiKey,

    [Description("Tool name '{Name}' is already published; skipping.")]
    [Holes(typeof(ToolNameTakenHoles))]
    ToolNameTaken,
}
