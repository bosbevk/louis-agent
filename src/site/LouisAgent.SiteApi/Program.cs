using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.SiteApi;

// The framework's site's host, as its composition names it. The parts run in their stages: the key check first, with
// the open door (Api:Door:Identities: the guide and the showroom's businesses) letting a visitor in, then the files,
// the pages and the routes.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(SiteApiComposition.Compose);
var app = builder.Build();
app.UseLouisAgent();
app.Run();
