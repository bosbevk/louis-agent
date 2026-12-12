using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.SiteApi;

/// <summary>
/// Sends old addresses from bookmarks and search results to the pages that replaced them. Moves within the site
/// keep their section addresses, and the comparison page moved to the framework site.
/// </summary>
public static class MovedPages
{
    /// <summary>The page addresses that moved within this site.</summary>
    public static IReadOnlyDictionary<string, string> Moves { get; } = new Dictionary<string, string>
    {
        ["/doctors-practice-demo"] = "/guesthouse-demo",
        ["/pricing"] = "/contact"
    };

    /// <summary>Where an old address lives now, or null when it never moved.</summary>
    public static string? Where(string path)
    {
        var parts = path.ToLowerInvariant().Trim('/').Split('/');
        if (!Moves.TryGetValue("/" + parts[0], out string? now)) return null;

        // What came after the old page (a section, a page of it) comes after the new one.
        return string.Join('/', parts.Skip(1).Prepend(now));
    }

    /// <summary>Sends old pages to their new addresses, including their section addresses for moves within the site.</summary>
    public static WebApplication MapMovedPages(this WebApplication app)
    {
        foreach (string old in Moves.Keys)
            app.MapGet(old + "/{**rest}", Redirect);

        app.MapGet("/csharp-ai-agent-framework", (HttpContext context) =>
            TypedResults.Redirect("https://framework.louis-agent.dev/comparison" + context.Request.QueryString,
                permanent: true));

        return app;
    }

    /// <summary>
    /// A permanent move, so a search engine keeps the new address, with the question the old one asked.
    /// </summary>
    private static RedirectHttpResult Redirect(HttpContext context) =>
        TypedResults.Redirect(Where(context.Request.Path)! + context.Request.QueryString, permanent: true);
}
