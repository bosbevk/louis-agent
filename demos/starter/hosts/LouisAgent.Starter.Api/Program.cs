using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Starter.Api;

// The starter's API, as its composition names it. The parts run in their stages: the accounts, then the key check,
// before any route.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(StarterApiComposition.Compose);
var app = builder.Build();
app.UseLouisAgent();
app.Run();
