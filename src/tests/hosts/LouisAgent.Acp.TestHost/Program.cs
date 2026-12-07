using LouisAgent.Acp;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Acp.TestHost;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// The ACP server as Rider starts it, on the builder's host with the console lifetime, for the subprocess test of its
// shutdown: the model waits until the stop cancels it, and the host says on stdout when it is disposed.
var builder = Host.CreateApplicationBuilder(args);
builder.AddLouisAgent(agent => agent.Console().Acp());

// The context made here, offline and without this machine's settings, in place of the one built from the environment.
// Its log folder is inside the folder it runs in, which the test makes and deletes, since a host with nowhere to keep
// its audit record doesn't start.
var workspace = new AgentOptions
{
    WorkspaceRoot = Directory.GetCurrentDirectory(),
    LogDirectory = Path.Combine(Directory.GetCurrentDirectory(), "logs"),
    RatesUrl = null
};
builder.Services.AddSingleton(AgentHost.Build(new CoreSettings(workspace, new LlmSettings(), new EngineLimits()),
    new WaitingModelFactory()));
builder.Services.AddSingleton<DisposalWitness>();

var host = builder.Build();
// Made now, so the host has it to dispose.
host.Services.GetRequiredService<DisposalWitness>();
await host.RunAcpAsync();
