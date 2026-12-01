using LouisAgent.Agents.Framework;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Packs.Docs;
using LouisAgent.SiteFrameworkApi;
using LouisAgent.SiteNow;
using LouisAgent.SiteNow.Hosting;

// The framework's own site's host: the framework's API running the framework Orbi, its evals and its budgets behind
// the admin key, and the site's pages, each drawn here as HTML for a search engine. The key check comes first, with
// the open door (OPEN_IDENTITIES: the framework Orbi) letting a visitor in. The docs pack takes settings, so the host
// builds its instance; the framework Orbi's package adds the rest with one line.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Web().Telemetry()
    .Api().Evals().Budgets()
    .Site<LouisAgent.SiteFramework.App>(FrameworkPageServices.Register,
        home: LouisAgent.SiteFramework.FrameworkAreas.Home)
    // What we're busy with and what shipped lately, read from GitHub for /now.
    .SiteNow(NowOptions.From(builder.Configuration))
    .AddPack(new DocsPack(DocsOptions.FromEnvironment()))
    .AddFrameworkOrbi());
var app = builder.Build();
app.UseLouisAgent();
app.Run();
