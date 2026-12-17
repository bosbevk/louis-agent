using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Mcp.Messages;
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

    /// <summary>A list was refused: why, and all that the server says of each tool the settings name.</summary>
    public void SayTheToolsAreRefused(string reason, string? version, IReadOnlyList<Tool> named)
    {
        var refused = new ToolsRefusedHoles(reason, ServerWords.ForLog(version));
        log.Log(LogLevel.Warning, McpServersLogMessage.ToolsRefused, refused);
        foreach (Tool tool in named) SayAllOf(tool);
    }

    /// <summary>All that a server says of one tool, nothing left out: a long text goes on lines of its own.</summary>
    private void SayAllOf(Tool tool)
    {
        ToolAnnotations? hints = tool.Annotations;
        var title = new SaidText(ToolText.Title, ServerWords.InParts(tool.Title));
        var secondTitle = new SaidText(ToolText.SecondTitle, ServerWords.InParts(hints?.Title));
        var takes = new SaidText(ToolText.Takes, ServerWords.InParts(tool.InputSchema));
        var gives = new SaidText(ToolText.Gives, ServerWords.InParts(tool.OutputSchema));
        var description = new SaidText(ToolText.Description, ServerWords.InParts(tool.Description));

        var said = new ToolSaidHoles(server, tool.Name, title.InLine, secondTitle.InLine,
            ServerWords.ForLog(hints?.ReadOnlyHint), ServerWords.ForLog(hints?.DestructiveHint),
            ServerWords.ForLog(hints?.IdempotentHint), ServerWords.ForLog(hints?.OpenWorldHint),
            takes.InLine, gives.InLine, description.InLine);
        log.Log(LogLevel.Warning, McpServersLogMessage.ToolSaid, said);
        foreach (SaidText text in (SaidText[])[title, secondTitle, takes, gives, description])
            SayPartsOf(tool.Name, text);
    }

    /// <summary>A text too long for its tool's line, a line for each part; nothing for one that fitted.</summary>
    private void SayPartsOf(string tool, SaidText text)
    {
        if (text.Parts.Count == 1) return;

        foreach ((int index, string words) in text.Parts.Index())
        {
            var part = new ToolSaidPartHoles(server, tool, text.Text.Wire(), index + 1, text.Parts.Count, words);
            log.Log(LogLevel.Warning, McpServersLogMessage.ToolSaidPart, part);
        }
    }

    /// <summary>The texts a server gives of a tool, by the names the tool's line has for them.</summary>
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

    /// <summary>One of the texts, in as many parts as it needs lines.</summary>
    private sealed record SaidText(ToolText Text, IReadOnlyList<string> Parts)
    {
        /// <summary>What the tool's own line says of it: the text, or that it follows.</summary>
        public string InLine
        {
            get
            {
                if (Parts.Count == 1) return Parts[0];

                var follows = new FollowsInPartsHoles(Parts.Count);
                return MessageText.Format(McpServersLogMessage.FollowsInParts, follows);
            }
        }
    }
}
