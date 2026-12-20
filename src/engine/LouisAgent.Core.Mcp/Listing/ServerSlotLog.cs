using LouisAgent.Abstractions.Logging;
using LouisAgent.Choices;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Checks;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;
using LouisAgent.Core.Mcp.Messages.Holes.Words;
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

    /// <summary>A check stopped the server, said in its own words: the pin seen, or how the token ended.</summary>
    public void SayItWasStopped(string ending)
    {
        var stopped = new ServerStoppedByACheckHoles(server, ending);
        log.Log(LogLevel.Warning, McpServersLogMessage.ServerStoppedByACheck, stopped);
    }

    /// <summary>Why a list didn't come, for a developer: the failure's words may hold the server's address.</summary>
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

    /// <summary>
    /// A list was refused: why, and all that the server says of these tools. Each line holds one text of the server's
    /// at most, at its end, so none can pass for words of ours.
    /// </summary>
    public void SayTheToolsAreRefused(string reason, string? version, IReadOnlyList<Tool> named)
    {
        var refused = new ToolsRefusedHoles(reason, ServerWords.ForLog(version));
        log.Log(LogLevel.Warning, McpServersLogMessage.ToolsRefused, refused);
        foreach (Tool tool in named) SayAllOf(tool);
    }

    /// <summary>All that a server says of one tool, nothing left out: its hints, then each of its texts.</summary>
    private void SayAllOf(Tool tool)
    {
        // The tool's name is one the settings name, letter for letter, so it is no text of the server's.
        ToolAnnotations? hints = tool.Annotations;
        var said = new ToolSaidHoles(server, tool.Name,
            ServerWords.ForLog(hints?.ReadOnlyHint), ServerWords.ForLog(hints?.DestructiveHint),
            ServerWords.ForLog(hints?.IdempotentHint), ServerWords.ForLog(hints?.OpenWorldHint));
        log.Log(LogLevel.Warning, McpServersLogMessage.ToolSaid, said);

        SayPartsOf(tool.Name, ToolText.Title, ServerWords.InParts(tool.Title));
        SayPartsOf(tool.Name, ToolText.SecondTitle, ServerWords.InParts(hints?.Title));
        SayPartsOf(tool.Name, ToolText.Takes, ServerWords.InParts(tool.InputSchema));
        SayPartsOf(tool.Name, ToolText.Gives, ServerWords.InParts(tool.OutputSchema));
        SayPartsOf(tool.Name, ToolText.Description, ServerWords.InParts(tool.Description));
    }

    /// <summary>One text of a tool, a line for each part it needs.</summary>
    private void SayPartsOf(string tool, ToolText text, IReadOnlyList<string> parts)
    {
        foreach ((int index, string words) in parts.Index())
        {
            var part = new ToolSaidPartHoles(server, tool, text.Wire(), index + 1, parts.Count, words);
            log.Log(LogLevel.Warning, McpServersLogMessage.ToolSaidPart, part);
        }
    }

    /// <summary>The texts a server gives of a tool, by the names their lines have for them.</summary>
    private enum ToolText
    {
        /// <summary>The tool's own title.</summary>
        [WireName("title")] Title,

        /// <summary>The title among its hints, where MCP has a place for one too.</summary>
        [WireName("second title")] SecondTitle,

        /// <summary>The schema of its arguments.</summary>
        [WireName("takes")] Takes,

        /// <summary>The schema of its answer.</summary>
        [WireName("gives")] Gives,

        /// <summary>What it says it does.</summary>
        [WireName("description")] Description,
    }
}
