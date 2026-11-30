using LouisAgent.Acp;
using LouisAgent.Acp.Rider;
using LouisAgent.Coding;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using Microsoft.Extensions.Hosting;

// The coding agent inside Rider. It loads what this demo's catalogue names, and asks Rider for its tools. A push waits
// for a person.
var builder = Host.CreateApplicationBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Ollama().OpenAi()
    .Web().Telemetry().RiderTools().Console()
    .Approvals(AskBeforePush.Instance)
    .AddCatalog(CodingCatalog.Create()));
await builder.Build().RunAcpAsync();
