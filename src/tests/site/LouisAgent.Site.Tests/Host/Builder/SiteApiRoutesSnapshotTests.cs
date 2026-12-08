using System.Text.Encodings.Web;
using System.Text.Json;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.SiteApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Host.Builder;

/// <summary>
/// The site's API is pinned: every route its program maps under <c>/v1</c>, and <c>/health</c>, against a committed
/// golden file, so a route that comes, goes or moves shows as a diff. The feature catalogue is held to the same file.
/// Set <c>LOUIS_UPDATE_GOLDEN=1</c> to rewrite it, review the diff, and commit it.
/// </summary>
[NonParallelizable]
public class SiteApiRoutesSnapshotTests
{
    /// <summary>The agent's key the host is built with.</summary>
    private const string AgentKey = "agent-key-for-the-route-snapshot";

    /// <summary>The admin's key the host is built with.</summary>
    private const string AdminKey = "admin-key-for-the-route-snapshot";

    /// <summary>The environment the host is built in, which no settings file is written for.</summary>
    private const string TestEnvironment = "Test";

    private static readonly string GoldenFile = Path.Combine(TestPaths.RepoRoot,
        "src/tests/site/LouisAgent.Site.Tests/Host/Builder/SiteApiRoutesSnapshot.json");

    private readonly Dictionary<string, string?> _before = [];

    /// <summary>Sets the keys the API reads as it is built.</summary>
    [SetUp]
    public void SetTheKeys()
    {
        foreach (string setting in new[] { "Api__ApiKey", "Api__Admin__Key", "Api__Auth" })
            _before[setting] = Environment.GetEnvironmentVariable(setting);
        Environment.SetEnvironmentVariable("Api__ApiKey", AgentKey);
        Environment.SetEnvironmentVariable("Api__Admin__Key", AdminKey);
        Environment.SetEnvironmentVariable("Api__Auth", null);
    }

    /// <summary>Puts the settings back.</summary>
    [TearDown]
    public void PutTheSettingsBack()
    {
        foreach (var (setting, value) in _before) Environment.SetEnvironmentVariable(setting, value);
    }

    /// <summary>The routes are the ones the golden file says, or the message shows them all as they are now.</summary>
    [Test]
    public async Task TheRoutes_MatchTheGoldenFile()
    {
        await using var app = Build();
        string actual = Snapshot(app);

        if (Environment.GetEnvironmentVariable("LOUIS_UPDATE_GOLDEN") == "1")
        {
            await File.WriteAllTextAsync(GoldenFile, actual);
            Assert.Pass($"Wrote {GoldenFile}; review its diff before committing.");
        }

        Assert.That(File.Exists(GoldenFile), $"No golden file; run with LOUIS_UPDATE_GOLDEN=1 to write {GoldenFile}.");
        Assert.That(actual, Is.EqualTo((await File.ReadAllTextAsync(GoldenFile)).ReplaceLineEndings("\n")),
            $"The site API's routes changed. If that is intended, rerun with LOUIS_UPDATE_GOLDEN=1. Now:\n{actual}");
    }

    /// <summary>
    /// The site's program as it composes itself, with an offline agent in place of the one built from this machine's
    /// settings, its routes mapped and not started.
    /// </summary>
    private static WebApplication Build()
    {
        // Named as the site's host and rooted at its files, so its static files and pages are the program's own.
        var named = new WebApplicationOptions
        {
            ApplicationName = "LouisAgent.SiteApi",
            EnvironmentName = TestEnvironment,
            WebRootPath = Path.Combine(TestPaths.RepoRoot, "src", "site", "LouisAgent.Site", "wwwroot")
        };
        var builder = WebApplication.CreateBuilder(named);
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(SiteApiComposition.Compose);
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits());
        builder.Services.AddSingleton(AgentHost.Build(settings, new NoModelFactory(),
            services: InMemoryAuditSink.Services));
        var app = builder.Build();

        app.UseLouisAgent();
        return app;
    }

    /// <summary>Every route under <c>/v1</c>, and <c>/health</c>, as "METHOD /pattern", sorted.</summary>
    private static string Snapshot(WebApplication app)
    {
        var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(route => (Route: route, Pattern: route.RoutePattern.RawText ?? ""))
            .Where(found => found.Pattern.StartsWith("/v1/") || found.Pattern == "/health")
            .Select(found => $"{Methods(found.Route)} {found.Pattern}")
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();
        var written = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        return JsonSerializer.Serialize(routes, written).ReplaceLineEndings("\n") + "\n";
    }

    /// <summary>The methods a route answers, or <c>ANY</c> when it names none.</summary>
    private static string Methods(RouteEndpoint route)
    {
        var methods = route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
        return methods is { Count: > 0 } ? string.Join(",", methods) : "ANY";
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The shared fake, which nothing here calls.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
