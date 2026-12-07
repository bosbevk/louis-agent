using System.Net;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.Site.Resumes.Sources;
using LouisAgent.SiteApi;
using LouisAgent.SiteApi.Resumes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Host.Builder;

/// <summary>
/// The stage regressions on louis-agent.dev's parts, as its program names them on the builder: a page answers,
/// a moved address is sent on before the site's fallback, the CV's open route answers on the API's group, and its
/// admin route takes the admin key the API's part read once, never the agent's.
/// </summary>
[NonParallelizable]
public class SiteOnTheBuilderTests
{
    /// <summary>The agent's key the host is started with.</summary>
    private const string AgentKey = "agent-key-for-the-site-tests";

    /// <summary>The admin's key the host is started with.</summary>
    private const string AdminKey = "admin-key-for-the-site-tests";

    private readonly Dictionary<string, string?> _before = [];
    private string _folder = "";

    /// <summary>Sets the keys, and a folder for the CV.</summary>
    [SetUp]
    public void SetTheKeys()
    {
        foreach (string setting in new[] { "Api__ApiKey", "Api__Admin__Key", "Api__Auth", "Api__Door__Identities__0" })
            _before[setting] = Environment.GetEnvironmentVariable(setting);
        Environment.SetEnvironmentVariable("Api__ApiKey", AgentKey);
        Environment.SetEnvironmentVariable("Api__Admin__Key", AdminKey);
        Environment.SetEnvironmentVariable("Api__Auth", null);
        Environment.SetEnvironmentVariable("Api__Door__Identities__0", null);
        _folder = Directory.CreateTempSubdirectory("louis-agent-cv-").FullName;
    }

    /// <summary>Puts the settings back, and the CV's folder away.</summary>
    [TearDown]
    public void PutTheSettingsBack()
    {
        foreach (var (setting, value) in _before) Environment.SetEnvironmentVariable(setting, value);
        Directory.Delete(_folder, recursive: true);
    }

    /// <summary>
    /// A page and a static file answer, and a moved address is sent on before the site's fallback could take it.
    /// </summary>
    [Test]
    public async Task APageAnswers_AndAMovedAddressIsSentOn()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var page = await client.GetAsync("/");
        var file = await client.GetAsync("/css/app.css");
        var moved = await client.GetAsync("/pricing");

        Assert.Multiple(() =>
        {
            Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(file.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the site's static files");
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.MovedPermanently));
            Assert.That(moved.Headers.Location?.ToString(), Is.EqualTo("/contact"));
        });
    }

    /// <summary>
    /// The CV's open route answers anyone on the API's group, and its admin route takes the admin key the API's part
    /// read once, never the agent's.
    /// </summary>
    [Test]
    public async Task TheCvsRoutes_AreOnTheApisGroup_BehindTheAdminKeyTheApiRead()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var open = await client.GetAsync("/v1/site/cv");
        var agents = await client.SendAsync(Get("/v1/admin/cv", AgentKey));
        var admins = await client.SendAsync(Get("/v1/admin/cv", AdminKey));

        Assert.Multiple(() =>
        {
            Assert.That(open.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized), "open to anyone");
            Assert.That(agents.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(admins.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>A request for a route, with the key it carries.</summary>
    private static HttpRequestMessage Get(string route, string key)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Headers.Add("x-api-key", key);
        return request;
    }

    /// <summary>The environment the test's host runs in, which no settings file is written for.</summary>
    private const string TestEnvironment = "Test";

    /// <summary>
    /// The site's parts named as its program names them, with an offline context in place of the one built from this
    /// machine's settings, on a test server.
    /// </summary>
    private async Task<WebApplication> StartAsync()
    {
        var resumes = new ResumeStore(_folder);
        // Named as the site's host, so the static files are those its manifest lists, and rooted at the site's own
        // files, so a page is drawn into its index.html, as the program serves them. Its environment is one no
        // settings file is written for, so it reads only appsettings.json's defaults, never Production's address.
        var named = new WebApplicationOptions
        {
            ApplicationName = "LouisAgent.SiteApi",
            EnvironmentName = TestEnvironment,
            WebRootPath = Path.Combine(TestPaths.RepoRoot, "src", "site", "LouisAgent.Site", "wwwroot")
        };
        var builder = WebApplication.CreateBuilder(named);
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(agent => agent
            .Api()
            .Pages(app => app.MapMovedPages())
            .Site<LouisAgent.Site.App>(services => SitePageServices.Register(services, resumes),
                home: LouisAgentDevAreas.Home)
            .Routes(v1 => v1.MapSiteResume(resumes)));
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits());
        builder.Services.AddSingleton(AgentHost.Build(settings, new NoModelFactory(),
            services: InMemoryAuditSink.Services));
        var app = builder.Build();

        app.UseLouisAgent();
        await app.StartAsync();
        return app;
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The shared fake, which nothing here calls.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
