using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;

namespace LouisAgent.Core.Mcp.Connecting.Acceptance;

/// <summary>
/// A call never left, since its server's last list isn't the one a person accepted. It is thrown before anything of the
/// call is sent and nowhere else, so whoever gets it knows that the tool didn't run.
/// </summary>
/// <param name="server">The server's name in the settings.</param>
internal sealed class ToolsNotAcceptedException(string server) : Exception(TextFor(server))
{
    /// <summary>What it says, in words that hold nothing of the server's.</summary>
    private static string TextFor(string server)
    {
        var notAccepted = new ToolsNotAcceptedHoles(server);
        return MessageText.Format(McpServersErrorMessage.ToolsNotAccepted, notAccepted);
    }
}
