using LouisAgent.Acp;
using LouisAgent.Acp.TestHost;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// The ACP server as Rider starts it, on the builder's host with the console lifetime, for FX281's subprocess test: the
// model waits until the stop cancels it, and the host says on stdout when it is disposed.
var builder = Host.CreateApplicationBuilder(args);
builder.AddLouisAgent(agent => agent.Console());

// The context made here, offline and without this machine's settings, in place of the one built from the environment.
var workspace = new AgentOptions
{
    WorkspaceRoot = Directory.GetCurrentDirectory(),
    RatesUrl = null
};
builder.Services.AddSingleton(AgentHost.Build(new LlmOptions(), workspace, new WaitingModelFactory()));
builder.Services.AddSingleton<DisposalWitness>();

var host = builder.Build();
// Made now, so the host has it to dispose.
host.Services.GetRequiredService<DisposalWitness>();
await host.RunAcpAsync();
