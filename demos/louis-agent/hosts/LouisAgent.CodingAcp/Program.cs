using LouisAgent.Acp;
using LouisAgent.CodingAcp;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Hosting;

// The coding agent inside Rider, as its composition names it, served to Rider over ACP.
var builder = Host.CreateApplicationBuilder(args);
builder.AddLouisAgent(CodingAcpComposition.Compose);
await builder.Build().RunAcpAsync();
