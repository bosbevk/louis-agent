using LouisAgent.Agents.Guide;
using LouisAgent.Agents.Showroom;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.Leads;
using LouisAgent.Site.Resumes.Sources;
using LouisAgent.SiteApi;
using LouisAgent.SiteApi.Resumes;
using LouisAgent.SiteNow;
using LouisAgent.SiteNow.Hosting;

// The framework's site's host: the site's pages as HTML, and the API the guide in the corner runs on. It adds the
// guide and the showroom's three businesses, each with one line, so a visitor reaches nothing else. The parts run in
// their stages: the key check first, with the open door (OPEN_IDENTITIES: the guide and the showroom's businesses)
// letting a visitor in, then the files, the pages and the routes.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent =>
{
    // Louis's CV as the admin's editor saved it, read by its routes and by the pages rendered here.
    var resumes = ResumeStore.From(builder.Configuration);
    agent.Anthropic().Web().Telemetry()
        .Api().Evals().Budgets()
        // The framework's pages moved under /framework, so their old addresses are sent on before the site's pages.
        .Pages(app => app.MapMovedPages())
        // The site's pages, each meant for search as its own HTML; the landing's sections sit under /home.
        .Site<LouisAgent.Site.App>(services => SitePageServices.Register(services, resumes),
            home: LouisAgent.Site.LouisAgentDevAreas.Home)
        // The CV's routes on the API's group: read by anyone, saved from the admin.
        .Routes(v1 => v1.MapSiteResume(resumes))
        // What we're busy with and what shipped lately, read from GitHub for /now.
        .SiteNow(NowOptions.From(builder.Configuration))
        // The packs that take settings, as instances built with the host's own; then the site's agents.
        .AddPack(new DocsPack(DocsOptions.FromEnvironment()))
        .AddPack(new LeadsPack(LeadsOptions.FromEnvironment()))
        .AddGuide()
        .AddWheatfieldKitchen().AddKoringlandAttorneys().AddSeemeeuGuesthouse();
});
var app = builder.Build();
app.UseLouisAgent();
app.Run();
