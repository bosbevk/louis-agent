using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Web.Now;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Framework.Reading;

/// <summary>
/// Asks the site's own host for the now report, as the browser's app does. When the host can't answer with one,
/// whether it refused because GitHub was never read, is down, or sent something that isn't a report, there is none,
/// so a page says so rather than show one made up.
/// </summary>
/// <remarks>
/// A Gateway (Fowler) over the one route, so the page and the Overview's band ask the same way and read the answer
/// with the wire's own options. The client is taken from the page's services if it is there: a page drawn on the
/// server, or in a test of something else, has no client with an address and asks nothing.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0042-the-web-shows-the-live-results.md">ADR 0042: the web shows the live results</seealso>
public sealed class NowApi(HttpClient? http)
{
    /// <summary>The route the site's host serves the report at.</summary>
    public const string Address = "v1/site/now";

    /// <summary>The reader for a page, with the client its services hold, if any.</summary>
    public static NowApi For(IServiceProvider services) => new(services.GetService<HttpClient>());

    /// <summary>
    /// We can only ask when the client knows the site's address: the browser's does, the server's own doesn't.
    /// </summary>
    public bool CanAsk => http?.BaseAddress is not null;

    /// <summary>The report the host holds, or none when it couldn't give one.</summary>
    public async Task<NowReport?> ReadAsync()
    {
        if (!CanAsk) return null;

        try
        {
            using var response = await http!.GetAsync(Address);
            // A refusal is the host saying it has no report: there is none to show.
            if (!response.IsSuccessStatusCode) return null;

            return await response.Content.ReadFromJsonAsync<NowReport>(NowJson.Options);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            return null;
        }
    }
}
