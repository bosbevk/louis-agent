using LouisAgent.Coding;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Mcp;
using Microsoft.Extensions.Hosting;

// The coding agent's tools for an MCP client. It publishes what this demo's catalogue names; the client brings its
// own model, so no provider is named.
var builder = Host.CreateApplicationBuilder(args);
builder.AddLouisAgent(agent => agent.Web().Telemetry().AddCatalog(CodingCatalog.Create()));
await builder.Build().RunMcpAsync(args);
