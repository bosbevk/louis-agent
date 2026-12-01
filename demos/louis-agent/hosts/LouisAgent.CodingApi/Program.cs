using LouisAgent.Api.Hosting;
using LouisAgent.CodingApi;
using LouisAgent.Core.Hosting.Builder;

// The coding agent's API, as its composition names it. The parts run in their stages: the accounts, so a signed-in
// person passes in place of the key, then the key check, before any file, page or route, since the agent can run
// shell commands and write files.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(CodingApiComposition.Compose);
var app = builder.Build();
app.UseLouisAgent();
app.Run();
