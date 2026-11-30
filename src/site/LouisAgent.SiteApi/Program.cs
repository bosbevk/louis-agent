using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Site.Resumes.Sources;
using LouisAgent.SiteApi;
using LouisAgent.SiteApi.Resumes;

// The framework's site's host (F124): the site's pages as HTML, and the API the guide in the corner runs on. It loads
// the guide and its three packs, so a visitor reaches nothing else. The parts run in their stages (F140.2): the key
// check first, with the open door (OPEN_IDENTITIES: the guide and the showroom's businesses) letting a visitor in, then
// the files, the pages and the routes.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent =>
{
    // Louis's CV as the admin's editor saved it (F142), read by its routes and by the pages rendered here.
    var resumes = ResumeStore.FromEnvironment();
    agent.Anthropic().Web().Telemetry()
        .Api().Evals().Budgets()
        // The framework's pages moved under /framework, so their old addresses are sent on before the site's pages.
        .Pages(app => app.MapMovedPages())
        // The site's pages, each meant for search as its own HTML (F121); the landing's sections sit under /home.
        .Site<LouisAgent.Site.App>(services => SitePageServices.Register(services, resumes),
            home: LouisAgent.Site.LouisAgentDevAreas.Home)
        // The CV's routes on the API's group: read by anyone, saved from the admin.
        .Routes(v1 => v1.MapSiteResume(resumes))
        .AddCatalog(SiteCatalog.Create());
});
var app = builder.Build();
app.UseLouisAgent();
app.Run();
