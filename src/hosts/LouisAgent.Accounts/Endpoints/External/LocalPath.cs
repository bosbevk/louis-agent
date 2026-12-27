using System.Buffers;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Accounts.Endpoints.External;

/// <summary>
/// Where the callback may send a browser after a provider's sign-in: a plain path of this site, and home for anything
/// else. The web has the same rule for its own pages; this is the server's.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.http.httpresults.redirecthttpresult.islocalurl">Microsoft: RedirectHttpResult.IsLocalUrl</seealso>
public static class LocalPath
{
    /// <summary>The site's home.</summary>
    public const string Home = "/";

    /// <summary>
    /// What a path, its query and its fragment are written with (RFC 3986), and a space. The colon is left out: in a
    /// query it comes encoded.
    /// </summary>
    private static readonly SearchValues<char> Written = SearchValues.Create(
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~!$&'()*+,;=@/?#[]% ");

    /// <summary>The path to send the browser to: one of ours, with a leading slash, else home.</summary>
    public static string Of(string? returnUrl)
    {
        string given = returnUrl ?? "";
        // The web gives a page of ours without its first slash.
        string path = given.StartsWith('/') ? given : "/" + given;
        if (given != given.Trim() || !IsPlain(path)) return Home;

        // A header holds ASCII only, so an accented letter and a space go out encoded.
        return Uri.TryCreate(path, UriKind.Relative, out var address)
            ? address.GetComponents(UriComponents.SerializationInfoString, UriFormat.UriEscaped)
            : Home;
    }

    /// <summary>Local by .NET's own check, written as an address is, and with a name between any two slashes.</summary>
    private static bool IsPlain(string path) =>
        RedirectHttpResult.IsLocalUrl(path)
        && path.All(letter => !char.IsAscii(letter) || Written.Contains(letter))
        && !path.Contains("//", StringComparison.Ordinal);
}
