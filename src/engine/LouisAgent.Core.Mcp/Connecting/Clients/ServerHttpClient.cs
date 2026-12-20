using System.Diagnostics;
using System.Net;
using LouisAgent.Core.Mcp.Connecting;

namespace LouisAgent.Core.Mcp.Connecting.Clients;

/// <summary>
/// Builds the one way a request leaves for a server: a client whose every request passes the address check, over
/// sockets that go straight to the server.
/// </summary>
internal static class ServerHttpClient
{
    /// <summary>How long a connection is used before a new one looks the server's name up again.</summary>
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The client every request to the server goes through. It has no limit of its own, which would look the same as
    /// the sockets' connect limit, so that one alone means a connection was never made.
    /// </summary>
    public static HttpClient Build(string server, Uri address, McpServerLimits limits, TimeProvider clock) =>
        new(new NamedAddressHandler(server, address, limits, clock, BuildSockets(limits)))
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };

    /// <summary>
    /// The sockets: straight to the server, with no redirect, proxy or cookie, and no header of our trace or its
    /// baggage. They open no compressed reply, so the bytes that are counted are the bytes that are kept.
    /// </summary>
    public static SocketsHttpHandler BuildSockets(McpServerLimits limits) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        // Not null, which would take the request out of our own trace too.
        ActivityHeadersPropagator = DistributedContextPropagator.CreateNoOutputPropagator(),
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = limits.ConnectTimeout,
        PooledConnectionLifetime = ConnectionsLastFor,
    };
}
