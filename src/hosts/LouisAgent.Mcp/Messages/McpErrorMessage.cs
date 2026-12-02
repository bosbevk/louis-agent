using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Mcp.Messages.Holes;

namespace LouisAgent.Mcp.Messages;

/// <summary>Exception texts for the MCP server: what is wrong with a setting and how to fix it.</summary>
public enum McpErrorMessage
{
    [Description("Unknown Mcp:Transport '{Value}'. Use {Supported}.")]
    [Holes(typeof(UnknownMcpTransportHoles))]
    UnknownMcpTransport,
}
