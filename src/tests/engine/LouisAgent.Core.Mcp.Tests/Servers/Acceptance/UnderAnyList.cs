using LouisAgent.Core.Mcp.Connecting;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Servers.Acceptance;

/// <summary>
/// Lists and calls over a connection with every list accepted, so a test about the connection itself says nothing of
/// what a person accepted.
/// </summary>
internal static class UnderAnyList
{
    /// <summary>The server's list, accepted whatever it is.</summary>
    public static Task<IReadOnlyList<Tool>> ListAsync(this ServerConnection connection,
        CancellationToken cancellationToken) =>
        connection.ListAsync(new AcceptsEveryList(), cancellationToken);

    /// <summary>What the server's tool answered, whatever it lists.</summary>
    public static Task<CallToolResult> CallAsync(this ServerConnection connection, string tool,
        IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken) =>
        connection.CallAsync(tool, arguments, new AcceptsEveryList(), cancellationToken);
}
