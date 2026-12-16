using System.Net;

namespace LouisAgent.Core.Guardrails.Auth;

/// <summary>
/// Whether a request was made to this machine, and from no web page another one served, so a host can turn away
/// another site's page in the browser of someone who can reach it. Pure, as <see cref="HostAuth"/> is.
/// </summary>
public static class ThisMachine
{
    /// <summary>The name every machine has for itself.</summary>
    private const string Localhost = "localhost";

    /// <summary>
    /// Whether the name a request was made to, without its port, is this machine: <c>localhost</c> or a loopback
    /// address.
    /// </summary>
    public static bool IsHost(string? host) =>
        string.Equals(host, Localhost, StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));

    /// <summary>
    /// Whether a request's <c>Origin</c> headers let it in. A caller that isn't a web page sends none, and a web page
    /// is let in only when this machine served it.
    /// </summary>
    public static bool AllowsOrigins(IReadOnlyList<string?> origins) =>
        origins switch
        {
            [] => true,
            [var only] => IsOrigin(only),
            // A browser sends one origin, so with more than one there is no telling which page called.
            _ => false,
        };

    /// <summary>Whether a web page's origin is this machine, by <c>localhost</c> or a loopback address.</summary>
    public static bool IsOrigin(string? origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var address)) return false;

        // The scheme is checked too, since .NET calls a file's address loopback as well.
        bool isWebAddress = address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps;

        // .NET reads the name "loopback" as localhost, though a network could give that name to another machine. So the
        // origin must also be written the way .NET writes it back, as a browser's is: a scheme, a host and a port.
        bool isAsWritten = origin == address.GetLeftPart(UriPartial.Authority);
        return isWebAddress && isAsWritten && address.IsLoopback;
    }
}
