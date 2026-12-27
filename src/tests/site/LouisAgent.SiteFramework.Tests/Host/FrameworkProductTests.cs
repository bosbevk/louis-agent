using System.Net;
using System.Net.Http.Json;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.SiteFrameworkApi;
using LouisAgent.Testing.Audit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.SiteFramework.Tests.Host;

/// <summary>
/// The framework's site names no product, so its host, composed as its program composes it from its own
/// appsettings.json, answers an address on no list as it answers any other: a visitor's chat reaches the route that
/// opens it, and a call with no key is turned away.
/// </summary>
[NonParallelizable]
public class FrameworkProductTests
{
    /// <summary>An address nothing lists.</summary>
    private const string Elsewhere = "an-address-on-no-list.example";

    /// <summary>The agent a visitor of the site talks to.</summary>
    private const string PublicAgent = "louis-agent-framework";

    /// <summary>The settings the host reads from the environment as it is built, the door open for a visitor.</summary>
    private static readonly IReadOnlyDictionary<string, string?> Settings = new Dictionary<string, string?>
    {
        ["Api__ApiKey"] = "agent-key-for-the-product-check",
        ["Api__Auth"] = null,
        ["Api__Door__Identities__0"] = PublicAgent,
        ["Api__Door__SessionsPerDay"] = "5"
    };

    private readonly Dictionary<string, string?> _before = [];

    /// <summary>Sets the host's settings.</summary>
    [SetUp]
    public void SetTheSettings()
    {
        foreach (var (setting, value) in Settings)
        {
            _before[setting] = Environment.GetEnvironmentVariable(setting);
            Environment.SetEnvironmentVariable(setting, value);
        }
    }

    /// <summary>Puts the settings back.</summary>
    [TearDown]
    public void PutTheSettingsBack()
    {
        foreach (var (setting, value) in _before) Environment.SetEnvironmentVariable(setting, value);
    }

    [Test]
    public async Task WithNoProductNamed_AnyAddressIsAnsweredAsBefore()
    {
        await using var app = await StartAsync();
        var client = app.GetTestClient();
        client.BaseAddress = new Uri($"http://{Elsewhere}");
        client.DefaultRequestHeaders.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        var opening = new Dictionary<string, string> { ["identity"] = PublicAgent };

        using var keyless = await client.GetAsync("/v1/sessions");
        using var visitor = await client.PostAsJsonAsync("/v1/sessions", opening);
        await app.StopAsync();

        Assert.Multiple(() =>
        {
            Assert.That(app.Services.GetRequiredService<ProductHosts>().IsEmpty);
            Assert.That(keyless.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            // The door let the visitor through: the route answered that this offline agent has no such identity.
            Assert.That(visitor.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }

    /// <summary>
    /// The site's program, rooted at its folder so it reads its appsettings.json, with an offline agent, started on a
    /// test server.
    /// </summary>
    private static async Task<WebApplication> StartAsync()
    {
        var named = new WebApplicationOptions
        {
            ApplicationName = "LouisAgent.SiteFrameworkApi",
            EnvironmentName = "Test",
            ContentRootPath = Path.Combine(TestPaths.RepoRoot, "src", "site", "LouisAgent.SiteFrameworkApi"),
            WebRootPath = Path.Combine(TestPaths.RepoRoot, "src", "site", "LouisAgent.SiteFramework", "wwwroot")
        };
        var builder = WebApplication.CreateBuilder(named);
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(SiteFrameworkApiComposition.Compose);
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
