using System.Net;
using System.Security.Claims;
using LouisAgent.Api.Budgets;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Config;
using LouisAgent.Api.Evals;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Hosting;

/// <summary>
/// F140.2's stage regressions, pinned first on a host built the way the programs build theirs today, and later on the
/// builder's: a call with no key is refused, one with the key is answered, and the admin's routes, the evals' and the
/// budgets', answer only the admin key. Each holds on the old host before any program moves.
/// </summary>
[NonParallelizable]
public class HostStagesTests
{
    /// <summary>The agent's key the host is started with, as AGENT_API_KEY.</summary>
    private const string AgentKey = "agent-key-for-the-stage-tests";

    /// <summary>The admin's key the host is started with, as ADMIN_API_KEY.</summary>
    private const string AdminKey = "admin-key-for-the-stage-tests";

    /// <summary>The settings the hosts read, set for each test and put back after.</summary>
    private static readonly string[] Settings = ["AGENT_API_KEY", "ADMIN_API_KEY", "AGENT_AUTH", "OPEN_IDENTITIES"];

    private readonly Dictionary<string, string?> _before = [];

    /// <summary>Sets the two keys, and clears what would open the door.</summary>
    [SetUp]
    public void SetTheKeys()
    {
        foreach (string setting in Settings) _before[setting] = Environment.GetEnvironmentVariable(setting);
        Environment.SetEnvironmentVariable("AGENT_API_KEY", AgentKey);
        Environment.SetEnvironmentVariable("ADMIN_API_KEY", AdminKey);
        Environment.SetEnvironmentVariable("AGENT_AUTH", null);
        Environment.SetEnvironmentVariable("OPEN_IDENTITIES", null);
    }

    /// <summary>Puts the settings back as they were.</summary>
    [TearDown]
    public void PutTheSettingsBack()
    {
        foreach (var (setting, value) in _before) Environment.SetEnvironmentVariable(setting, value);
    }

    /// <summary>A call with no key is refused, and one with the key is answered: the key stage runs first.</summary>
    [TestCase(HostBuiltBy.TodaysWay)]
    [TestCase(HostBuiltBy.TheBuilder)]
    public async Task TheKey_RefusesACallWithout_AndAnswersOneWith(HostBuiltBy built)
    {
        await using var app = await StartAsync(built);
        using var client = app.GetTestClient();

        var without = await client.GetAsync("/v1/toolsets");
        var with = await client.SendAsync(Get("/v1/toolsets", AgentKey));

        Assert.Multiple(() =>
        {
            Assert.That(without.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(with.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>
    /// Who you are runs before the key: a person signed in by a who-you-are part, named after the API, passes the key
    /// check on the app's own call, as a signed-in person does through the accounts. A stand-in signs them in, so the
    /// test needs no database.
    /// </summary>
    [Test]
    public async Task ASignedInPerson_PassesTheKey_ThoughTheirPartIsNamedAfterTheApi()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(agent => agent.Api().Services.AddSingleton(new HostPart(HostStage.WhoYouAre,
            stage => stage.App.Use((context, next) =>
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity("signed-in"));
                return next(context);
            }))));
        builder.Services.AddSingleton(ApiTestHost.BareHost());
        await using var app = builder.Build();
        app.UseLouisAgent();
        await app.StartAsync();

        var request = new HttpRequestMessage(HttpMethod.Get, "/v1/toolsets");
        request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        var answer = await app.GetTestClient().SendAsync(request);

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>The evals' and the budgets' routes answer the admin key, and refuse the agent's.</summary>
    [TestCase("/v1/admin/evals", HostBuiltBy.TodaysWay)]
    [TestCase("/v1/admin/budgets", HostBuiltBy.TodaysWay)]
    [TestCase("/v1/admin/evals", HostBuiltBy.TheBuilder)]
    [TestCase("/v1/admin/budgets", HostBuiltBy.TheBuilder)]
    public async Task AnAdminRoute_AnswersTheAdminKey_AndRefusesTheAgents(string route, HostBuiltBy built)
    {
        await using var app = await StartAsync(built);
        using var client = app.GetTestClient();

        var agents = await client.SendAsync(Get(route, AgentKey));
        var admins = await client.SendAsync(Get(route, AdminKey));

        Assert.Multiple(() =>
        {
            Assert.That(agents.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(admins.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>A request for a route, with the key it carries.</summary>
    private static HttpRequestMessage Get(string route, string key)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Headers.Add("x-api-key", key);
        return request;
    }

    /// <summary>The host, built either way, started on a test server.</summary>
    private static async Task<WebApplication> StartAsync(HostBuiltBy built)
    {
        var app = built == HostBuiltBy.TodaysWay ? TodaysWay() : TheBuilders();
        await app.StartAsync();
        return app;
    }

    /// <summary>
    /// A host on the builder: its parts named once in <c>AddLouisAgent</c>, then run by <c>UseLouisAgent</c>, with
    /// the test's offline context in place of the one the builder would build from this machine's settings.
    /// </summary>
    private static WebApplication TheBuilders()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(agent => agent.Api().Evals().Budgets());
        builder.Services.AddSingleton(ApiTestHost.BareHost());
        var app = builder.Build();

        app.UseLouisAgent();
        return app;
    }

    /// <summary>
    /// A host built as louis-agent.dev's program builds it today, without its site: the API, the evals and the
    /// budgets, the key check, then the routes, the admin key read from the settings.
    /// </summary>
    private static WebApplication TodaysWay()
    {
        var host = ApiTestHost.BareHost();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddLouisAgentApi(host);
        var evals = new EvalsOptions(DataFolder: null, JudgeModel: null, ApiUrl: null, ApiKey: null);
        builder.AddLouisAgentEvals(host, new FakeChatClient(), evals);
        builder.AddLouisAgentBudgets(host);
        var app = builder.Build();

        app.UseLouisAgentKey();
        app.MapLouisAgentApi(host);
        string? adminKey = AdminOptions.FromEnvironment().AdminKey;
        app.MapLouisAgentHostGroup().MapLouisAgentEvals(adminKey).MapLouisAgentBudgets(adminKey);
        return app;
    }

    /// <summary>How a test's host was built.</summary>
    public enum HostBuiltBy
    {
        /// <summary>As the programs build theirs today, call by call.</summary>
        TodaysWay,

        /// <summary>On the builder, with <c>AddLouisAgent</c> and <c>UseLouisAgent</c>.</summary>
        TheBuilder,
    }
}
