namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>
/// One route by its verb, such as <c>GET</c>, and its address, read the same from the catalogue and from a host's
/// route snapshot so the two can be compared.
/// </summary>
internal sealed record CatalogueRoute(string Verb, string Address)
{
    /// <summary>The verbs a route is written with, as HTTP says them, and <c>ANY</c> for one that takes all.</summary>
    public static readonly string[] Verbs = ["GET", "POST", "PUT", "DELETE", "PATCH", "ANY"];

    /// <summary>
    /// Reads a route from text that starts with a verb and a space, such as <c>GET /v1/sessions</c>. Who may call it,
    /// a closing slash and a query are left off the address.
    /// </summary>
    public static bool TryParse(string text, out CatalogueRoute route)
    {
        route = new CatalogueRoute("", "");
        int space = text.IndexOf(' ');
        if (space < 0) return false;

        string verb = text[..space];
        if (!Verbs.Contains(verb)) return false;

        route = new CatalogueRoute(verb, AddressOf(text[(space + 1)..]));
        return true;
    }

    /// <summary>The address alone, with the access a snapshot writes after it, a query and a closing slash off.</summary>
    private static string AddressOf(string text)
    {
        string address = text.Split(' ')[0].Split('?')[0];
        return address.Length > 1 ? address.TrimEnd('/') : address;
    }
}
