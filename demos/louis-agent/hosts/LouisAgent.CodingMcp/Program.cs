using LouisAgent.Coding;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Mcp;

// The coding agent's tools for an MCP client. It publishes what this demo's catalogue names; the client brings its
// own model, so no provider is named. The builder is the one MCP_TRANSPORT needs, and the server runs on that one host.
var builder = McpHost.CreateBuilder(args);
builder.AddLouisAgent(agent => agent.Mcp().Web().Telemetry().AddCatalog(CodingCatalog.Create()));
await builder.RunMcpAsync();
