using System.Buffers;

namespace LouisAgent.Web.Accounts.Client.Navigation;

/// <summary>
/// Where to go after a sign-in: a plain page of this site, and home for anything else. The server has the same rule
/// for the addresses it sends a browser to.
/// </summary>
public static class SafeReturn
{
    /// <summary>The site's home, the default.</summary>
    public const string Home = "./";

    /// <summary>
    /// What a path, its query and its fragment are written with (RFC 3986), and a space. The colon is left out: in a
    /// query it comes encoded.
    /// </summary>
    private static readonly SearchValues<char> Written = SearchValues.Create(
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~!$&'()*+,;=@/?#[]% ");

    /// <summary>The page to go to: one of ours, without its first slash, else home.</summary>
    public static string Of(string? returnUrl)
    {
        string given = returnUrl ?? "";
        // The rule reads the page as a path from the site's root.
        string path = given.StartsWith('/') ? given : "/" + given;
        if (given != given.Trim() || !IsPlain(path)) return Home;

        // A space inside and an accented letter go on encoded, as the server sends them.
        if (!Uri.TryCreate(path, UriKind.Relative, out var address)) return Home;
        string page = address.GetComponents(UriComponents.SerializationInfoString, UriFormat.UriEscaped)[1..];
        // With no page named, a query or a fragment is home's; alone it would be the page the browser is on.
        return page.Length == 0 || page[0] is '?' or '#' ? Home + page : page;
    }

    /// <summary>Written as an address is, with no control character, and with a name between any two slashes.</summary>
    private static bool IsPlain(string path) =>
        path.All(letter => !char.IsControl(letter) && (!char.IsAscii(letter) || Written.Contains(letter)))
        && !path.Contains("//", StringComparison.Ordinal);
}
