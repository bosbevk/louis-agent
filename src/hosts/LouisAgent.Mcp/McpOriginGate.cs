using LouisAgent.Abstractions.Messages;
using LouisAgent.Mcp.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace LouisAgent.Mcp;

/// <summary>
/// Keeps another site's web page from calling the tools through the browser of someone who can reach the server. It
/// holds with the server's key on or off.
/// </summary>
/// <seealso href="https://modelcontextprotocol.io/specification/2025-11-25/basic/transports#security-warning">MCP: a server must check the Origin header</seealso>
internal static class McpOriginGate
{
    /// <summary>Puts the origin check in front of every request, so a refused one reaches nothing after it.</summary>
    public static void Use(WebApplication app) =>
        app.Use(async (context, next) =>
        {
            if (IsAllowed(context.Request.Headers.Origin))
            {
                await next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync(MessageText.Format(McpText.ForeignOrigin));
        });

    /// <summary>
    /// A caller that isn't a web page sends no <c>Origin</c>, and is let in. A web page is let in only when this
    /// machine served it.
    /// </summary>
    private static bool IsAllowed(StringValues origins) =>
        origins switch
        {
            [] => true,
            [var only] => IsThisMachine(only),
            // A browser sends one origin, so with more than one there is no telling which page called.
            _ => false,
        };

    /// <summary>Whether a web page's origin is this machine, by <c>localhost</c> or a loopback address.</summary>
    private static bool IsThisMachine(string? origin)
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
