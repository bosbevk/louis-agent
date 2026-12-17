using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Listing;

/// <summary>
/// What the log says of one server as its lists come, go wrong or don't come. It is the one place a person reads the
/// server's own words, so they are there before anything is accepted.
/// </summary>
internal sealed class ServerSlotLog(string server, ILogger log)
{
    /// <summary>The server went silent, at the start or later.</summary>
    public void SayItIsSilent()
    {
        var silent = new ServerSilentHoles(server);
        log.Log(LogLevel.Warning, McpServersLogMessage.ServerSilent, silent);
    }

    /// <summary>Why a list didn't come, for a developer: the failure's own words may hold the server's address.</summary>
    public void SayWhy(Exception why)
    {
        var silentWhy = new ServerSilentWhyHoles(server, ServerWords.ForLog($"{why}"));
        log.Log(LogLevel.Debug, McpServersLogMessage.ServerSilentWhy, silentWhy);
    }

    /// <summary>The server gave a list after it was silent.</summary>
    public void SayItAnswers()
    {
        var answers = new ServerAnswersHoles(server);
        log.Log(LogLevel.Information, McpServersLogMessage.ServerAnswers, answers);
    }

    /// <summary>The server's tools are the accepted ones, after they were refused.</summary>
    public void SayTheToolsAreAccepted()
    {
        var accepted = new ToolsAcceptedHoles(server);
        log.Log(LogLevel.Information, McpServersLogMessage.ToolsAccepted, accepted);
    }

    /// <summary>A list was refused: why, and all that the server says of each tool the settings name.</summary>
    public void SayTheToolsAreRefused(string reason, string? version, IReadOnlyList<Tool> named)
    {
        var refused = new ToolsRefusedHoles(reason, ServerWords.ForLog(version));
        log.Log(LogLevel.Warning, McpServersLogMessage.ToolsRefused, refused);
        foreach (Tool tool in named)
        {
            ToolSaidHoles said = SaidOf(tool);
            log.Log(LogLevel.Warning, McpServersLogMessage.ToolSaid, said);
        }
    }

    /// <summary>One tool as its server describes it.</summary>
    private ToolSaidHoles SaidOf(Tool tool) => new(
        server,
        tool.Name,
        ServerWords.ForLog(tool.Title),
        ServerWords.ForLog(tool.Annotations?.Title),
        ServerWords.ForLog(tool.Annotations?.ReadOnlyHint),
        ServerWords.ForLog(tool.Annotations?.DestructiveHint),
        ServerWords.ForLog(tool.Annotations?.IdempotentHint),
        ServerWords.ForLog(tool.Annotations?.OpenWorldHint),
        ServerWords.ForLog(tool.InputSchema),
        ServerWords.ForLog(tool.OutputSchema),
        ServerWords.ForLog(tool.Description));
}
