using LouisAgent.Agents.Framework;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Audit.Mongo;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using LouisAgent.SiteNow.Hosting;

namespace LouisAgent.SiteFrameworkApi;

/// <summary>
/// The framework's own site's host: the framework's API running the framework Orbi, its evals and its budgets, and
/// the site's pages, each drawn as HTML for a search engine.
/// </summary>
public static class SiteFrameworkApiComposition
{
    /// <summary>Names the host's parts and its catalogue on the builder.</summary>
    public static void Compose(LouisAgentBuilder agent) => agent
        // Anthropic's models run the site; Ollama's provider lets a developer run its agent on a local model.
        .Anthropic().Ollama().Web().Telemetry()
        // The audit record kept in MongoDB when Agent:AuditStore says so; the file stays the default.
        .MongoAudit()
        .Api().Evals().Budgets()
        .Site<LouisAgent.SiteFramework.App>(FrameworkPageServices.Register,
            home: LouisAgent.SiteFramework.FrameworkAreas.Home)
        // What we're busy with and what shipped lately, read from GitHub for /now.
        .SiteNow()
        // The framework Orbi's package adds its agent with one line; the builder reads its docs pack's settings.
        .AddFrameworkOrbi();
}
