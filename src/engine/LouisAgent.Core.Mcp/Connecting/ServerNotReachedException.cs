using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// A message to a server never left, since no connection was made for it. <see cref="NamedAddressHandler"/> alone
/// throws it, so whoever asked for a tool call and gets this knows that the tool didn't run.
/// </summary>
/// <param name="server">The server's name; its address is only in the failure under this one.</param>
/// <param name="why">.NET's own failure.</param>
internal sealed class ServerNotReachedException(string server, Exception why) : Exception(TextFor(server), why)
{
    /// <summary>What it says, in words that hold no address.</summary>
    private static string TextFor(string server)
    {
        var notReached = new ServerNotReachedHoles(server);
        return MessageText.Format(McpServersErrorMessage.ServerNotReached, notReached);
    }
}
