using System.Globalization;
using System.Text.Json;
using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tools;

/// <summary>
/// A server's answer as the model reads it: its text, and a line for each thing that isn't text, all of it framed as
/// outside text.
/// </summary>
/// <param name="Text">The whole text, its frame included.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed record ServerToolAnswer(string Text)
{
    /// <summary>What a server answered, framed and named for the tool as the agent calls it.</summary>
    public static ServerToolAnswer Of(CallToolResult answer, string tool) => Framed(WordsOf(answer), tool);

    /// <summary>
    /// What a server said of a tool that failed, cut to the longest result the host lets the model read: core shortens
    /// an answer, and leaves a failure as it is.
    /// </summary>
    public static ServerToolAnswer OfRefusal(CallToolResult refusal, string tool, TurnLimits turns) =>
        Framed(ProcessRunner.Truncate(WordsOf(refusal), turns.ToolResultCharacters), tool);

    /// <summary>These words as a tool's result from outside.</summary>
    private static ServerToolAnswer Framed(string words, string tool)
    {
        var source = new OutsideSource(OutsideSourceKind.ToolResult, tool);
        return new ServerToolAnswer(new OutsideText(source, words).Framed());
    }

    /// <summary>All that a server answered, a line for each thing in it, or that there was nothing.</summary>
    private static string WordsOf(CallToolResult answer)
    {
        // A server may send a null where MCP has a list, which the SDK passes on.
        IList<ContentBlock> content = answer.Content ?? [];
        List<string> lines = [.. content.Select(LineOf)];

        // What has a text has it for the model, so its structured value would only say the same again.
        bool hasText = content.OfType<TextContentBlock>().Any(block => !string.IsNullOrWhiteSpace(block.Text));
        if (!hasText && answer.StructuredContent is { } value) lines.Insert(0, TextOf(value));
        return lines.All(string.IsNullOrWhiteSpace)
            ? MessageText.Format(McpServersToolMessage.NothingAnswered)
            : string.Join('\n', lines);
    }

    /// <summary>One piece of an answer: a text as it is, and a line for anything else, never nothing.</summary>
    private static string LineOf(ContentBlock? block) => block switch
    {
        TextContentBlock text => text.Text,
        ResourceLinkBlock link => LineOf(link),
        ImageContentBlock => MessageText.Format(McpServersToolMessage.PictureLeftOut),
        AudioContentBlock => MessageText.Format(McpServersToolMessage.SoundLeftOut),
        EmbeddedResourceBlock => MessageText.Format(McpServersToolMessage.FileLeftOut),
        _ => MessageText.Format(McpServersToolMessage.OtherKindLeftOut),
    };

    /// <summary>
    /// A link's name, kind and size. Its address stays out, so the model never has one a server chose.
    /// </summary>
    private static string LineOf(ResourceLinkBlock link)
    {
        var given = new LinkGivenHoles(OnOneLine(link.Name), OnOneLine(link.MimeType), SizeOf(link));
        return MessageText.Format(McpServersToolMessage.LinkGiven, given);
    }

    /// <summary>A link's size in bytes, when the server gave one.</summary>
    private static string SizeOf(ResourceLinkBlock link)
    {
        if (link.Size is not { } bytes) return MessageText.Format(McpServersToolMessage.LinkPartNotGiven);

        var size = new LinkSizeHoles(bytes.ToString("N0", CultureInfo.InvariantCulture));
        return MessageText.Format(McpServersToolMessage.LinkSize, size);
    }

    /// <summary>What a server said of a link, with every line end and run of spaces made one space.</summary>
    private static string OnOneLine(string? said) =>
        string.IsNullOrWhiteSpace(said)
            ? MessageText.Format(McpServersToolMessage.LinkPartNotGiven)
            : ServerWords.OnOneLine(said);

    /// <summary>
    /// A structured value as text: a string's own words, nothing for a null, and any other as its JSON.
    /// </summary>
    private static string TextOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        _ => ServerWords.OnOneLine(value),
    };
}
