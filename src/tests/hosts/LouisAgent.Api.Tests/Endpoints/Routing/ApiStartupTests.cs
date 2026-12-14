using System.Net;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Routing;

/// <summary>
/// A program calls the API's building blocks itself, so it could forget one. Forgetting the key check must stop it
/// starting, because the agent behind these routes can run shell commands and write files.
/// </summary>
public class ApiStartupTests
{
    /// <summary>The routes won't map until the key check has run, so a program can't start open by accident.</summary>
    [Test]
    public async Task TheRoutes_RefuseToMap_WithoutTheKeyCheck()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();

        Assert.That(() => app.MapLouisAgentApi(ApiTestHost.BareHost()),
            Throws.InvalidOperationException.With.Message.Contains("UseLouisAgentKey"));
    }

    /// <summary>
    /// A host's own routes go on the API's group (F142), which is held to the same rule: no key check, no group.
    /// </summary>
    [Test]
    public async Task AHostsOwnGroup_RefusesToMap_WithoutTheKeyCheck()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();

        Assert.That(() => app.MapLouisAgentHostGroup(),
            Throws.InvalidOperationException.With.Message.Contains("UseLouisAgentKey"));
    }

    /// <summary>
    /// With <c>Api:Auth</c> off and no key the API names no caller, so it won't start while a lasting hash key is set,
    /// and says both settings.
    /// </summary>
    [Test]
    public async Task OpenOnPurpose_WithALastingHashKey_WontStart_NamingBothSettings()
    {
        var host = ApiTestHost.BareHost();
        host.Agent.AuditHashKey = Convert.ToBase64String(new byte[32]);
        await using var app = OpenApi(host);

        Assert.That(() => app.UseLouisAgentKey(), Throws.InvalidOperationException
            .With.Message.Contains("Api:Auth").And.Message.Contains("Agent:AuditHashKey"));
    }

    /// <summary>
    /// On the builder, as a program builds it, the hash key comes from the host's own settings: with <c>Api:Auth</c>
    /// off and <c>Agent:AuditHashKey</c> set the API won't start, and says both settings.
    /// </summary>
    [Test]
    public async Task OnTheBuilder_OpenOnPurpose_WithALastingHashKey_WontStart_NamingBothSettings()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Api:ApiKey"] = "";
        builder.Configuration["Api:Auth"] = "off";
        builder.Configuration["Agent:AuditHashKey"] = Convert.ToBase64String(new byte[32]);
        builder.AddLouisAgent(agent => agent.Api());
        await using var app = builder.Build();

        Assert.That(() => app.UseLouisAgent(), Throws.InvalidOperationException
            .With.Message.Contains("Api:Auth").And.Message.Contains("Agent:AuditHashKey"));
    }

    /// <summary>
    /// With <c>Api:Auth</c> off, no key and no lasting hash key, the API starts open: a call without a key is answered.
    /// </summary>
    [Test]
    public async Task OpenOnPurpose_WithoutALastingHashKey_StartsOpen()
    {
        var host = ApiTestHost.BareHost();
        await using var app = OpenApi(host);

        Assert.That(() => app.UseLouisAgentKey(), Throws.Nothing);
        app.MapLouisAgentApi(host);
        await app.StartAsync();
        var answer = await app.GetTestClient().GetAsync("/v1/toolsets");

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// The API built on this agent with <c>Api:Auth</c> off and its key blank, on a test server: a machine's own key
    /// can't decide the test.
    /// </summary>
    private static WebApplication OpenApi(AgentHostContext host)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Api:ApiKey"] = "";
        builder.Configuration["Api:Auth"] = "off";
        builder.AddLouisAgentApi(host);
        return builder.Build();
    }
}
