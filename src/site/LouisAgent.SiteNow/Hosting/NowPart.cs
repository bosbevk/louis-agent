using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.SiteNow.Reading.Planning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow.Hosting;

/// <summary>Registers the cached /now route, its Planning project reader, and its public GitHub commit reader.</summary>
public static class NowPart
{
    private static readonly Type GitHubClientKey = typeof(GitHubRepo);
    private static readonly Type PlanningClientKey = typeof(PlanningRepo);
    private const string UserAgent =
        "louis-agent/1.0 (+https://github.com/bosbevk/louis-agent; reads public commit history for the /now page)";
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(15);

    public static LouisAgentBuilder SiteNow(this LouisAgentBuilder agent)
    {
        SettingsSection.Bind<NowOptions>(agent.Services, NowOptions.Section);
        agent.Services.TryAddSingleton(TimeProvider.System);
        agent.Services.AddKeyedSingleton(GitHubClientKey, GitHubClient);
        agent.Services.AddKeyedSingleton(PlanningClientKey, PlanningClient);
        agent.Services.AddSingleton(GitHubReader);
        agent.Services.AddSingleton(PlanningReader);
        agent.Services.AddSingleton<NowCache>();
        return agent.Routes(v1 => v1.MapSiteNow());
    }

    private static GitHubRepo GitHubReader(IServiceProvider services)
    {
        var client = services.GetRequiredKeyedService<HttpClient>(GitHubClientKey);
        var log = services.GetRequiredService<ILogger<GitHubRepo>>();
        var options = services.GetRequiredService<NowOptions>();
        return new GitHubRepo(client, log) { Options = options };
    }

    private static PlanningRepo PlanningReader(IServiceProvider services)
    {
        var client = services.GetRequiredKeyedService<HttpClient>(PlanningClientKey);
        return new PlanningRepo(client);
    }

    private static HttpClient GitHubClient(IServiceProvider services, object? key)
    {
        var handler = new SocketsHttpHandler { PooledConnectionLifetime = ConnectionsLastFor };
        var client = new HttpClient(handler);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }

    private static HttpClient PlanningClient(IServiceProvider services, object? key) =>
        new(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionsLastFor });
}
