using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.SiteFrameworkApi;

// The framework's own site's host, as its composition names it. The key check comes first, with the open door
// (Api:Door:Identities: the framework Orbi) letting a visitor in.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(SiteFrameworkApiComposition.Compose);
var app = builder.Build();
app.UseLouisAgent();
app.Run();
