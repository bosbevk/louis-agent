using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Reads;
using ModelContextProtocol;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// A server answered a read with nothing at that address, as one does once what a link pointed to is gone. Whoever
/// read knows the server was reached and holds nothing there any more.
/// </summary>
/// <param name="server">The server's name; the address is only in the failure under this one.</param>
/// <param name="why">The server's own error.</param>
internal sealed class ResourceNotFoundException(string server, Exception why) : Exception(TextFor(server), why)
{
    /// <summary>
    /// Whether a server's error says it has nothing at the address: the newer protocol's code for it, or the older
    /// one's, which a client is to take as well.
    /// </summary>
    public static bool IsSaidBy(McpProtocolException failure) =>
        failure.ErrorCode is McpErrorCode.InvalidParams or McpErrorCode.ResourceNotFound;

    /// <summary>What it says, in words that hold no address.</summary>
    private static string TextFor(string server)
    {
        var notFound = new ResourceNotFoundHoles(server);
        return MessageText.Format(McpServersErrorMessage.ResourceNotFound, notFound);
    }
}
