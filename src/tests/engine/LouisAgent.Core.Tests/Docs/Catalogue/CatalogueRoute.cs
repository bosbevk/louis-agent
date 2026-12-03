namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>One route as the catalogue writes it: its verb, such as <c>GET</c>, and its address.</summary>
internal sealed record CatalogueRoute(string Verb, string Address)
{
    /// <summary>The verbs a route is written with, the way HTTP says them.</summary>
    public static readonly string[] Verbs = ["GET", "POST", "PUT", "DELETE", "PATCH"];

    /// <summary>Reads a route from text that starts with a verb and a space, such as <c>GET /v1/sessions</c>.</summary>
    public static bool TryParse(string text, out CatalogueRoute route)
    {
        route = new CatalogueRoute("", "");
        int space = text.IndexOf(' ');
        if (space < 0) return false;

        string verb = text[..space];
        if (!Verbs.Contains(verb)) return false;

        route = new CatalogueRoute(verb, text[(space + 1)..]);
        return true;
    }
}
