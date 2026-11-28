using LouisAgent.Api;
using LouisAgent.Api.Config;
using LouisAgent.Api.Budgets;
using LouisAgent.Api.Evals;
using LouisAgent.Api.Site;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Site.Resumes.Sources;
using LouisAgent.SiteApi;
using LouisAgent.SiteApi.Resumes;

// The framework's site's host (F124): the site's pages as HTML, and the API the guide in the corner runs on. It loads
// the guide and its three packs, so a visitor reaches nothing else.
var services = new HostServices(WebAccess.Create, OtlpTelemetry.Instance, Providers: [AnthropicProvider.Instance]);
var host = AgentHost.Build(SiteCatalog.Create(), services);
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgentApi(host);
// The evals of the site's agents (F126.3.1): read at start-up, run one at a time in the background, the judge on the
// host's provider and its ledger.
var evals = EvalsOptions.FromEnvironment();
builder.AddLouisAgentEvals(host, EvalsStartup.JudgeClient(host, services.ClientFactory(), evals), evals);
// The budgets (F7.1): what the agents may spend, kept where the chats are, and a visitor's own day.
builder.AddLouisAgentBudgets(host);
var app = builder.Build();

// The key check comes before any route; the open door (OPEN_IDENTITIES: the guide and the showroom's businesses)
// lets a visitor in without one.
app.UseLouisAgentKey();

// The framework's pages moved under /framework, so their old addresses are sent on first.
app.MapMovedPages();

// The site's files, and any other path loads the app: a page meant for search as its own HTML (F121), rendered with
// the words its pages read; the landing's sections sit under /home.
// Louis's CV as the admin's editor saved it (F142), read by its routes and by the pages rendered here.
var resumes = ResumeStore.FromEnvironment();

app.MapStaticAssets();
app.MapLouisAgentSite(typeof(LouisAgent.Site.App).Assembly,
    services => SitePageServices.Register(services, resumes), home: LouisAgent.Site.LouisAgentDevAreas.Home);

app.MapLouisAgentApi(host);

// The site's own routes, on the API's group: the CV, read by anyone and saved from the admin, the evals and the
// budgets, the admin's alone, and a visitor's own day, read by their session.
string? adminKey = AdminOptions.FromEnvironment().AdminKey;
app.MapLouisAgentHostGroup().MapSiteResume(resumes, adminKey).MapLouisAgentEvals(adminKey)
    .MapLouisAgentBudgets(adminKey);
app.Run();
