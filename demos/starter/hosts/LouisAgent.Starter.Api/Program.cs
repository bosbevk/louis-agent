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

// The starter's API: the framework's API serving the starter site, with the framework's accounts opted in (when
// Accounts:SqlUrl is set). A site names its identity and packs in the catalogue; the starter has none yet, so its
// agent is core alone. The parts run in their stages (F140.2): the accounts, then the key check, before any route.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Ollama().OpenAi()
    .Web().Telemetry()
    .Api().Accounts(AccountsOptions.From(builder.Configuration))
    // The web app's files, and any path that isn't an API route loads it: the landing as its own HTML (F121).
    .Site<LouisAgent.Starter.App>(services =>
    {
        services.AddSingleton(new LouisAgent.Web.Text.ChatText());
        services.AddSingleton(new HttpClient());
    })
    .AddCatalog(AgentCatalog.CoreOnly));
var app = builder.Build();
app.UseLouisAgent();
app.Run();
