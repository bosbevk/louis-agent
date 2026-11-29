using LouisAgent.Cli;
using LouisAgent.Coding;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using Microsoft.Extensions.Hosting;

// Usage: LouisAgent.CodingCli [prompt]. It loads what this demo's catalogue names.
// No args for the builder: they are the prompt, never the host's settings.
var builder = Host.CreateApplicationBuilder();
builder.AddLouisAgent(agent => agent
    .Anthropic().Ollama().OpenAi()
    .Web().Telemetry().Console()
    .AddCatalog(CodingCatalog.Create()));
await builder.Build().RunCliAsync(args);
