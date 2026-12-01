using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LouisAgent.SiteNow.Hosting;

/// <summary>
/// The /now report as a part of a site's host: one cache that reads GitHub at most once in fifteen minutes, the
/// reader it asks, and the route the page reads it from, on the API's group.
/// </summary>
/// <remarks>
/// A part a library adds through the builder's services, so a host takes it with one line and reads its setting from
/// its own section. The reader's client is a singleton the host's container makes and lets go, held under the
/// reader's type so no other part is handed it, its connections renewed every fifteen minutes as Microsoft advises for
/// a long-lived client.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0038-the-browser-says-what-it-is.md">ADR 0038: the browser says what it is</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient-guidelines">Microsoft: guidelines for using HttpClient</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/dependency-injection-guidelines#disposal-of-services">Microsoft: the disposal of services</seealso>
public static class NowPart
{
    /// <summary>The key the reader's client is held under in the host: the reader's own type.</summary>
    private static readonly Type ClientKey = typeof(GitHubRepo);

    /// <summary>
    /// Who reads GitHub, in the form GitHub asks for: our product's name, with the page a reader can learn about us
    /// on and what it reads for.
    /// </summary>
    private const string UserAgent =
        "louis-agent/1.0 (+https://github.com/bosbevk/louis-agent; reads its own repository for the /now page)";

    /// <summary>How long a connection to GitHub is kept before a new one is opened.</summary>
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(15);

    /// <summary>Takes the /now report: its setting, the cache, the reader of GitHub, and the route.</summary>
    public static LouisAgentBuilder SiteNow(this LouisAgentBuilder agent)
    {
        // Its setting, the host's Now section.
        agent.Services.AddSingleton(new BoundSection(NowOptions.Section, typeof(NowOptions)));
        agent.Services.AddOptions<NowOptions>().BindConfiguration(NowOptions.Section);

        // The host's own clock when it has one, so the cache and the rest of the host read the same time.
        agent.Services.TryAddSingleton(TimeProvider.System);
        agent.Services.AddKeyedSingleton(ClientKey, GitHubClient);
        agent.Services.AddSingleton(Reader);
        agent.Services.AddSingleton<NowCache>();
        return agent.Routes(v1 => v1.MapSiteNow());
    }

    /// <summary>The reader of GitHub, on the client the host holds for it, with the host's log and setting.</summary>
    private static GitHubRepo Reader(IServiceProvider services)
    {
        var client = services.GetRequiredKeyedService<HttpClient>(ClientKey);
        var log = services.GetRequiredService<ILogger<GitHubRepo>>();
        var options = services.GetRequiredService<IOptions<NowOptions>>().Value;
        return new GitHubRepo(client, log) { Options = options };
    }

    /// <summary>
    /// The reader's client, made by the host's container the first time the reader is built: honest about who it is,
    /// its connections renewed as they age.
    /// </summary>
    private static HttpClient GitHubClient(IServiceProvider services, object? key)
    {
        var renewed = new SocketsHttpHandler { PooledConnectionLifetime = ConnectionsLastFor };
        var client = new HttpClient(renewed);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }
}
