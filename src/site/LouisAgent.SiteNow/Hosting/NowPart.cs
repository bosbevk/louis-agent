using LouisAgent.Api.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow.Hosting;

/// <summary>
/// The /now report as a part of a site's host: one cache that reads GitHub at most once in fifteen minutes, the
/// reader it asks, and the route the page reads it from, on the API's group.
/// </summary>
/// <remarks>
/// A part a library adds through the builder's services, with the host's routes door for its route, so a host takes
/// it with one line and nothing is wired by hand. The host reads the options and hands them in, as it does a pack's.
/// The reader's client lives as long as the host, so its connections are renewed every fifteen minutes to follow a
/// change of GitHub's addresses, as Microsoft advises for a long-lived client. It says who it is, our product and
/// where to read about it, and never passes for a browser.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0038-the-browser-says-what-it-is.md">ADR 0038: the browser says what it is</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient-guidelines">Microsoft: guidelines for using HttpClient</seealso>
public static class NowPart
{
    /// <summary>
    /// Who reads GitHub, in the form GitHub asks for: our product's name, with the page a reader can learn about us
    /// on and what it reads for.
    /// </summary>
    private const string UserAgent =
        "louis-agent/1.0 (+https://github.com/bosbevk/louis-agent; reads its own repository for the /now page)";

    /// <summary>How long a connection to GitHub is kept before a new one is opened.</summary>
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(15);

    /// <summary>Takes the /now report: the cache, the reader of GitHub with these options, and the route.</summary>
    public static LouisAgentBuilder SiteNow(this LouisAgentBuilder agent, NowOptions options)
    {
        // The host's own clock when it has one, so the cache and the rest of the host read the same time.
        agent.Services.TryAddSingleton(TimeProvider.System);
        agent.Services.AddSingleton(services => Reader(options, services));
        agent.Services.AddSingleton<NowCache>();
        return agent.Routes(v1 => v1.MapSiteNow());
    }

    /// <summary>The reader of GitHub, on a client of its own, with the host's log and these options.</summary>
    private static GitHubRepo Reader(NowOptions options, IServiceProvider services)
    {
        var log = services.GetRequiredService<ILogger<GitHubRepo>>();
        var reader = new GitHubRepo(GitHubClient(), log) { Options = options };
        return reader;
    }

    /// <summary>The reader's client: honest about who it is, its connections renewed as they age.</summary>
    private static HttpClient GitHubClient()
    {
        var renewed = new SocketsHttpHandler { PooledConnectionLifetime = ConnectionsLastFor };
        var client = new HttpClient(renewed);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }
}
