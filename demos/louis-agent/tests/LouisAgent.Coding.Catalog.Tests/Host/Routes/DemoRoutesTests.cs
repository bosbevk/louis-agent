using System.Net;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Hosting;
using LouisAgent.CodingApi;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Coding.Tests.Host.Routes;

/// <summary>
/// The demo's program maps every kind of route a host with accounts can have: the API's, the evals', the budgets', a
/// site's files and its pages. Each says who may call it, since one that doesn't is shut once the accounts are on.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public class DemoRoutesTests
{
    /// <summary>
    /// No route of the program is left unmarked, the one a developer's run adds for files made since it started among
    /// them.
    /// </summary>
    [Test]
    public async Task EveryRouteOfTheProgram_SaysWhoMayCallIt()
    {
        await using var app = BuildTheProgram();

        var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().ToList();

        var unmarked = routes.Where(route => RouteAccessExtensions.CallersOf(route) == RouteCallers.None)
            .Select(route => route.DisplayName);
        Assert.Multiple(() =>
        {
            Assert.That(routes.Select(route => route.RoutePattern.RawText),
                Has.Some.Contains("path:file").And.Some.EndsWith(".css").And.Some.EqualTo("/v1/admin/evals"));
            Assert.That(unmarked, Is.Empty);
        });
    }

    /// <summary>
    /// A file and a page of the site are anyone's on a host with accounts, so whoever comes to sign in gets both.
    /// </summary>
    [TestCase("/index.html")]
    [TestCase("/")]
    public async Task AFileAndAPage_AnswerAnyone(string path)
    {
        await using var app = BuildTheProgram();
        await app.StartAsync();

        using var answer = await app.GetTestClient().GetAsync(path);

        Assert.That((answer.StatusCode, answer.Content.Headers.ContentType?.MediaType),
            Is.EqualTo((HttpStatusCode.OK, "text/html")));
        await app.StopAsync();
    }

    /// <summary>The program as it composes itself, on an agent with no model, its routes mapped.</summary>
    private static WebApplication BuildTheProgram()
    {
        // Named as the program, for its files, and in no environment that reads a developer's secrets.
        var named = new WebApplicationOptions
        {
            ApplicationName = "LouisAgent.CodingApi",
            EnvironmentName = "Test",
            WebRootPath = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/web/LouisAgent.CodeReview/wwwroot")
        };
        var builder = WebApplication.CreateBuilder(named);
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Api:ApiKey"] = "a-key-for-the-routes",
            // What a developer's run turns on for the files it serves.
            ["ReloadStaticAssetsAtRuntime"] = "true"
        });
        builder.AddLouisAgent(CodingApiComposition.Compose);
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits());
        builder.Services.AddSingleton(AgentHost.Build(settings, new NoModelFactory(),
            services: InMemoryAuditSink.Services));
        // The accounts as the key check looks for them, without their database.
        builder.Services.AddSingleton<ITenantAccess>(new NobodysTenants());
        var app = builder.Build();

        app.UseLouisAgent();
        return app;
    }

    /// <summary>Accounts with nobody in them.</summary>
    private sealed class NobodysTenants : ITenantAccess
    {
        /// <inheritdoc />
        public Task<TenantScope?> FindScopeAsync(string product, string person, string? chosen,
            CancellationToken cancellationToken = default) => Task.FromResult<TenantScope?>(null);
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <inheritdoc />
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
