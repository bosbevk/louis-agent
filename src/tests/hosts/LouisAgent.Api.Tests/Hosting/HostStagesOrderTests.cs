using System.Net;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Hosting;

/// <summary>
/// <c>UseLouisAgent</c> runs the parts a library registered through the builder's <c>Services</c>, from outside
/// core, in their stages (Louis's constraints, 2026-11-30): in the stages' fixed order whatever order they were named
/// in, in the order they were named within a stage, and a routes part on the API's own group.
/// </summary>
[NonParallelizable]
public class HostStagesOrderTests
{
    /// <summary>
    /// Parts named out of order run who-you-are, the key, files, pages, and two pages parts in the order named.
    /// </summary>
    [Test]
    public void PartsNamedOutOfOrder_RunInTheStagesOrder_AndInTheirOrderWithinAStage()
    {
        var ran = new List<string>();
        var app = HostWith(agent =>
        {
            Part(agent, HostStage.Pages, "first pages", ran);
            Part(agent, HostStage.WhoYouAre, "who you are", ran);
            Part(agent, HostStage.Files, "files", ran);
            Part(agent, HostStage.TheKey, "the key", ran);
            Part(agent, HostStage.Pages, "second pages", ran);
        });

        app.UseLouisAgent();

        Assert.That(ran, Is.EqualTo(new[] { "who you are", "the key", "files", "first pages", "second pages" }));
    }

    /// <summary>A host whose program named no part is refused, and told what to call.</summary>
    [Test]
    public void AHostWithNoPart_IsRefused_SayingWhatToCall()
    {
        var app = HostWith(_ => { });

        var refused = Assert.Throws<InvalidOperationException>(() => app.UseLouisAgent());

        Assert.That(refused!.Message, Does.Contain("AddLouisAgent"));
    }

    /// <summary>A routes part maps on the API's own group, so its route answers under <c>/v1</c>.</summary>
    [Test]
    public async Task ARoutesPart_MapsOnTheApisGroup()
    {
        string? auth = Environment.GetEnvironmentVariable("Api__Auth");
        Environment.SetEnvironmentVariable("Api__Auth", "off");
        try
        {
            await using var app = HostWith(agent =>
            {
                ApiSettingsBinding.Add(agent.Services);
                agent.Services.AddSingleton(new HostPart(HostStage.TheKey, stage => stage.App.UseLouisAgentKey()));
                agent.Services.AddSingleton(new HostPart(HostStage.Routes,
                    stage => stage.Group.MapGet("/hello", () => Results.Ok())));
            });

            app.UseLouisAgent();
            await app.StartAsync();
            var answer = await app.GetTestClient().GetAsync("/v1/hello");

            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        finally
        {
            Environment.SetEnvironmentVariable("Api__Auth", auth);
        }
    }

    /// <summary>
    /// A routes part is handed the API's own group, whose rule is the key's: on a host
    /// with no key stage it is refused, saying the key check is missing, so a routes part never maps open by accident.
    /// </summary>
    [Test]
    public void ARoutesPart_OnAHostWithNoKeyStage_IsRefused()
    {
        var app = HostWith(agent => agent.Services.AddSingleton(new HostPart(HostStage.Routes,
            stage => stage.Group.MapGet("/hello", () => Results.Ok()))));

        var refused = Assert.Throws<InvalidOperationException>(() => app.UseLouisAgent());

        Assert.That(refused!.Message, Does.Contain("UseLouisAgentKey"));
    }

    /// <summary>A part, as a library would register one, that writes down when it runs.</summary>
    private static void Part(LouisAgentBuilder agent, HostStage stage, string name, List<string> ran) =>
        agent.Services.AddSingleton(new HostPart(stage, _ => ran.Add(name)));

    /// <summary>A web host on the builder, its parts named by <paramref name="parts"/>, on a test server.</summary>
    private static WebApplication HostWith(Action<LouisAgentBuilder> parts)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(parts);
        return builder.Build();
    }
}
