using LouisAgent.CodingMcp;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Mcp;

// The coding agent's tools for an MCP client, as its composition names them. The builder is the one Mcp:Transport
// needs, and the server runs on that one host.
var builder = McpHost.CreateBuilder(args);
builder.AddLouisAgent(CodingMcpComposition.Compose);
await builder.RunMcpAsync();
