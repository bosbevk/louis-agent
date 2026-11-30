using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.SiteFrameworkApi;

// The framework's own site's host: the framework's API running the framework Orbi on its two packs, its evals and
// its budgets behind the admin key, and the site's pages, each drawn here as HTML for a search engine. The key check
// comes first, with the open door (OPEN_IDENTITIES: the framework Orbi) letting a visitor in (F140.2's stages).
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Web().Telemetry()
    .Api().Evals().Budgets()
    .Site<LouisAgent.SiteFramework.App>(FrameworkPageServices.Register,
        home: LouisAgent.SiteFramework.FrameworkAreas.Home)
    .AddCatalog(FrameworkCatalog.Create()));
var app = builder.Build();
app.UseLouisAgent();
app.Run();
