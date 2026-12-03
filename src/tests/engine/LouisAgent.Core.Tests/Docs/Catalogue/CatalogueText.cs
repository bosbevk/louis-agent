namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>
/// What the feature catalogue names in code font, across all its pages: each name, and each route written as its
/// verb and address.
/// </summary>
internal sealed record CatalogueText(IReadOnlySet<string> Names, IReadOnlyList<CatalogueRoute> Routes)
{
    /// <summary>The catalogue's pages, read as they are on disk now.</summary>
    public static CatalogueText Read()
    {
        var spans = Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "src/docs/catalogue"), "*.md")
            .SelectMany(page => CodeSpans(File.ReadAllText(page)))
            .ToList();

        List<CatalogueRoute> routes = [];
        foreach (string span in spans)
            if (CatalogueRoute.TryParse(span, out var route))
                routes.Add(route);

        return new CatalogueText(spans.ToHashSet(), routes);
    }

    /// <summary>The text between each pair of backticks on a page.</summary>
    private static IEnumerable<string> CodeSpans(string page) =>
        page.Split('`').Where((_, index) => index % 2 == 1);
}
