using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Coding;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Audit.Mongo;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;

namespace LouisAgent.CodingApi;

/// <summary>
/// The coding agent's API: the code-review app with the framework's accounts, its agents' evals and the budgets, a
/// push that waits for a person, and what this demo's catalogue names.
/// </summary>
public static class CodingApiComposition
{
    /// <summary>Names the host's parts and its catalogue on the builder.</summary>
    public static void Compose(LouisAgentBuilder agent) => agent
        .Anthropic().Ollama().OpenAi()
        .Web().Telemetry()
        // The audit record kept in MongoDB when Agent:AuditStore says so; the file stays the default.
        .MongoAudit()
        .Api().Accounts().Evals().Budgets()
        // The code-review app: the chat and the admin, none meant for search, so each answers the plain shell.
        .Site<LouisAgent.CodeReview.App>(services =>
        {
            services.AddSingleton(new LouisAgent.Web.Text.ChatText());
            services.AddSingleton(new HttpClient());
        })
        .Approvals(AskBeforePush.Instance)
        .AddCoding();
}
