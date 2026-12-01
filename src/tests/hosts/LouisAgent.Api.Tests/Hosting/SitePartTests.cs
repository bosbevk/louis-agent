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
/// A site and its own pages and routes as parts: <c>Site&lt;App&gt;()</c> serves its files then its pages,
/// <c>Pages(…)</c> named before it comes before its fallback, and <c>Routes(…)</c> maps on the API's own group, so
/// its route answers under <c>/v1</c>.
/// </summary>
[NonParallelizable]
public class SitePartTests
{
    /// <summary>The site's files are served before its pages, and pages named before it come first.</summary>
    [Test]
    public void TheSitesOwnPages_NamedFirst_ComeBeforeItsFallback()
    {
        var app = HostWith(agent => agent.Pages(_ => { }).Site<SitePartTests>());

        var parts = app.Services.GetServices<HostPart>().ToList();

        Assert.That(parts.Select(part => part.Stage),
            Is.EqualTo(new[] { HostStage.Pages, HostStage.Files, HostStage.Pages }),
            "the site's own pages part first, then the site's files and its fallback, in the order named");
    }

    /// <summary>A site's own route maps on the API's group, and answers under <c>/v1</c>.</summary>
    [Test]
    public async Task ASitesOwnRoute_AnswersOnTheApisGroup()
    {
        string? auth = Environment.GetEnvironmentVariable("Api__Auth");
        Environment.SetEnvironmentVariable("Api__Auth", "off");
        try
        {
            await using var app = HostWith(agent =>
            {
                ApiSettingsBinding.Add(agent.Services);
                agent.Services.AddSingleton(new HostPart(HostStage.TheKey, stage => stage.App.UseLouisAgentKey()));
                agent.Routes(v1 => v1.MapGet("/mine", () => Results.Ok()));
            });

            app.UseLouisAgent();
            await app.StartAsync();
            var answer = await app.GetTestClient().GetAsync("/v1/mine");

            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        finally
        {
            Environment.SetEnvironmentVariable("Api__Auth", auth);
        }
    }

    /// <summary>A web host on the builder, its parts named by <paramref name="parts"/>, on a test server.</summary>
    private static WebApplication HostWith(Action<LouisAgentBuilder> parts)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddLouisAgent(parts);
        return builder.Build();
    }
}
