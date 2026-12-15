using LouisAgent.Agents.Guide;
using LouisAgent.Agents.Showroom;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Audit.Mongo;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.Site.Resumes.Sources;
using LouisAgent.SiteApi.Resumes;
using LouisAgent.SiteNow.Hosting;

namespace LouisAgent.SiteApi;

/// <summary>
/// The framework's site's host: the site's pages as HTML, the API the guide in the corner runs on, and the guide and
/// the showroom's three businesses, each with one line, so a visitor reaches nothing else.
/// </summary>
public static class SiteApiComposition
{
    /// <summary>Names the host's parts and its catalogue on the builder.</summary>
    public static void Compose(LouisAgentBuilder agent)
    {
        // Louis's CV as the admin's editor saved it, read by its routes and by the pages rendered here.
        var resumes = ResumeStore.From(agent);
        // Anthropic's models run the site; Ollama's provider lets a developer run its agents on a local model.
        agent.Anthropic().Ollama().Web().Telemetry()
            // The audit record kept in MongoDB when Agent:AuditStore says so; the file stays the default.
            .MongoAudit()
            .Api().Evals().Budgets()
            // The framework's pages moved under /framework, so their old addresses are sent on before the site's pages.
            .Pages(app => app.MapMovedPages())
            // The site's pages, each meant for search as its own HTML; the landing's sections sit under /home.
            .Site<LouisAgent.Site.App>(services => SitePageServices.Register(services, resumes),
                home: LouisAgent.Site.LouisAgentDevAreas.Home)
            // The CV's routes on the API's group: read by anyone, saved from the admin.
            .Routes(v1 => v1.MapSiteResume(resumes))
            // What we're busy with and what shipped lately, read from GitHub for /now.
            .SiteNow()
            // The site's agents; the builder reads their packs' settings from the host's configuration.
            .AddGuide()
            .AddWheatfieldKitchen().AddKoringlandAttorneys().AddSeemeeuGuesthouse();
    }
}
