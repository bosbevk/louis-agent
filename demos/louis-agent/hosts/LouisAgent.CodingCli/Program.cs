using LouisAgent.Cli;
using LouisAgent.CodingCli;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Hosting;

// Usage: LouisAgent.CodingCli [prompt]. It runs the coding agent its composition names, as a chat in the terminal.
// No args for the builder: they are the prompt, never the host's settings.
var builder = Host.CreateApplicationBuilder();
builder.AddLouisAgent(agent =>
{
    CodingCliComposition.Compose(agent);
    // Room above a half-typed message, so what a long task logs shows without an Enter.
    agent.ChatLines();
});
await builder.Build().RunCliAsync(args);
