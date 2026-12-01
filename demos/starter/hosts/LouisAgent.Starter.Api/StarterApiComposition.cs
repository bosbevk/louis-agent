using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;

namespace LouisAgent.Starter.Api;

/// <summary>
/// The starter's API: the framework's API serving the starter site, with the framework's accounts opted in. The
/// starter names no identity or pack yet, so its agent is core alone.
/// </summary>
public static class StarterApiComposition
{
    /// <summary>Names the host's parts and its catalogue on the builder.</summary>
    public static void Compose(LouisAgentBuilder agent) => agent
        .Anthropic().Ollama().OpenAi()
        .Web().Telemetry()
        .Api().Accounts(AccountsOptions.From(agent.Configuration))
        // The web app's files, and any path that isn't an API route loads it: the landing as its own HTML.
        .Site<LouisAgent.Starter.App>(services =>
        {
            services.AddSingleton(new LouisAgent.Web.Text.ChatText());
            services.AddSingleton(new HttpClient());
        })
        .AddCatalog(AgentCatalog.CoreOnly);
}
