using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Coding;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;

// The coding agent's API. It loads what this demo's catalogue names, and serves the code-review app, with the
// framework's accounts when Accounts:SqlUrl is set, its agents' evals, the triage team's among them, and the budgets.
// The parts run in their stages: the accounts, so a signed-in person passes in place of the key, then the key check,
// before any file, page or route, since the agent can run shell commands and write files. A push waits for a person.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Ollama().OpenAi()
    .Web().Telemetry()
    .Api().Accounts(AccountsOptions.From(builder.Configuration)).Evals().Budgets()
    // The code-review app: the chat and the admin, none meant for search, so each answers the plain shell.
    .Site<LouisAgent.CodeReview.App>(services =>
    {
        services.AddSingleton(new LouisAgent.Web.Text.ChatText());
        services.AddSingleton(new HttpClient());
    })
    .Approvals(AskBeforePush.Instance)
    .AddCatalog(CodingCatalog.Create()));
var app = builder.Build();
app.UseLouisAgent();
app.Run();
