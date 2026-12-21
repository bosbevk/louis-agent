using System.Diagnostics;
using System.Net;
using System.Net.Security;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Credentials;

namespace LouisAgent.Core.Mcp.Connecting.Clients;

/// <summary>
/// Builds the one way a request leaves for a server: a client whose every request passes the address check, over
/// sockets that go straight to the server and show its certificate to the pin check.
/// </summary>
internal static class ServerHttpClient
{
    /// <summary>How long a connection is used before a new one looks the server's name up again.</summary>
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The client every request to the server goes through. It has no limit of its own, which would look the same as
    /// the sockets' connect limit, so that one alone means a connection was never made.
    /// </summary>
    public static HttpClient Build(string server, Uri address, IReadOnlyList<CertificatePin> pins,
        IServerTokens? tokens, McpServerLimits limits, TimeProvider clock)
    {
        var pinCheck = new CertificatePinCheck(pins);
        HttpMessageHandler sockets = BuildSockets(limits, pinCheck);

        // Under the address check, so a request to another address is refused before the product is asked for a token.
        HttpMessageHandler checkedOnes =
            tokens is null ? sockets : new ServerTokenHandler(server, tokens, limits, clock, sockets);
        var named = new NamedAddressHandler(server, address, limits, clock, pinCheck, checkedOnes);
        return new HttpClient(named) { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>
    /// The sockets: straight to the server, with no redirect, proxy or cookie, and no header of our trace or its
    /// baggage. They open no compressed reply, so the bytes that are counted are the bytes that are kept.
    /// </summary>
    public static SocketsHttpHandler BuildSockets(McpServerLimits limits, CertificatePinCheck pinCheck) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        // Not null, which would take the request out of our own trace too.
        ActivityHeadersPropagator = DistributedContextPropagator.CreateNoOutputPropagator(),
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = limits.ConnectTimeout,
        PooledConnectionLifetime = ConnectionsLastFor,
        // With pins, no session is resumed, so every new connection shows its certificate to the check.
        SslOptions = new SslClientAuthenticationOptions
        {
            RemoteCertificateValidationCallback = pinCheck.Accepts,
            AllowTlsResume = !pinCheck.IsPinned,
        },
    };
}
