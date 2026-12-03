namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>
/// What the feature catalogue names in code font, across all its pages: each name, and each route written as its
/// verb and address.
/// </summary>
internal sealed record CatalogueText(IReadOnlySet<string> Names, IReadOnlyList<CatalogueRoute> Routes)
{
    /// <summary>The verbs a route is written with in the catalogue.</summary>
    private static readonly string[] Verbs = ["GET", "POST", "PUT", "DELETE", "PATCH"];

    /// <summary>The catalogue's pages, read once for every test.</summary>
    public static CatalogueText Read()
    {
        var spans = Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "src/docs/catalogue"), "*.md")
            .SelectMany(page => CodeSpans(File.ReadAllText(page)))
            .ToList();

        return new CatalogueText(spans.ToHashSet(), [.. spans.Select(RouteOf).OfType<CatalogueRoute>()]);
    }

    /// <summary>The text between each pair of backticks on a page.</summary>
    private static IEnumerable<string> CodeSpans(string page) =>
        page.Split('`').Where((_, index) => index % 2 == 1);

    /// <summary>The route a span names, when it starts with a verb and a space.</summary>
    private static CatalogueRoute? RouteOf(string span)
    {
        int space = span.IndexOf(' ');
        if (space < 0) return null;

        string verb = span[..space];
        return Verbs.Contains(verb) ? new CatalogueRoute(verb, span[(space + 1)..]) : null;
    }
}
