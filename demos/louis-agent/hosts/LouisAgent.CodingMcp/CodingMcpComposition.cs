using LouisAgent.Coding;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Mcp;

namespace LouisAgent.CodingMcp;

/// <summary>
/// The coding agent's tools for an MCP client: the MCP server, web access, telemetry and what this demo's catalogue
/// names. The client brings its own model, so no provider is named.
/// </summary>
public static class CodingMcpComposition
{
    /// <summary>Names the host's parts and its catalogue on the builder.</summary>
    public static void Compose(LouisAgentBuilder agent) => agent.Mcp().Web().Telemetry().AddCoding();
}
