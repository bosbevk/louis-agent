using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.SiteNow.Reading.Notion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow.Hosting;

/// <summary>Registers the cached /now route, its Notion project reader, and its public GitHub commit reader.</summary>
public static class NowPart
{
    private static readonly Type GitHubClientKey = typeof(GitHubRepo);
    private static readonly Type NotionClientKey = typeof(NotionRepo);
    private const string UserAgent =
        "louis-agent/1.0 (+https://github.com/bosbevk/louis-agent; reads public commit history for the /now page)";
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(15);

    public static LouisAgentBuilder SiteNow(this LouisAgentBuilder agent)
    {
        SettingsSection.Bind<NowOptions>(agent.Services, NowOptions.Section);
        agent.Services.TryAddSingleton(TimeProvider.System);
        agent.Services.AddKeyedSingleton(GitHubClientKey, GitHubClient);
        agent.Services.AddKeyedSingleton(NotionClientKey, NotionClient);
        agent.Services.AddSingleton(GitHubReader);
        agent.Services.AddSingleton(NotionReader);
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

    private static NotionRepo NotionReader(IServiceProvider services)
    {
        var client = services.GetRequiredKeyedService<HttpClient>(NotionClientKey);
        var options = services.GetRequiredService<NowOptions>();
        return new NotionRepo(client, options);
    }

    private static HttpClient GitHubClient(IServiceProvider services, object? key)
    {
        var handler = new SocketsHttpHandler { PooledConnectionLifetime = ConnectionsLastFor };
        var client = new HttpClient(handler);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }

    private static HttpClient NotionClient(IServiceProvider services, object? key) =>
        new(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionsLastFor });
}
