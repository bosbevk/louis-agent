using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Words;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// A server's own words made fit for a line of ours: on one line, and in the log within a length too, with the
/// characters nobody sees written as their numbers.
/// </summary>
internal static class ServerWords
{
    /// <summary>The most characters of one text a log line holds.</summary>
    private const int MostInLine = 2000;

    /// <summary>Microsoft's options, which leave letters and tags as they are, written on one line.</summary>
    private static readonly JsonSerializerOptions Compact = new(AIJsonUtilities.DefaultOptions)
    {
        WriteIndented = false,
    };

    /// <summary>The words with every line end and run of spaces made one space.</summary>
    public static string OnOneLine(string said) =>
        string.Join(' ', said.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A JSON value on one line, its letters as they are.</summary>
    public static string OnOneLine(JsonElement value) => JsonSerializer.Serialize(value, Compact);

    /// <summary>
    /// What a server said of one part of a thing it sent, as a name or a kind, on one line, or that it said nothing.
    /// </summary>
    public static string PartOf(string? said) =>
        string.IsNullOrWhiteSpace(said)
            ? MessageText.Format(McpServersToolMessage.LinkPartNotGiven)
            : OnOneLine(said);

    /// <summary>The words whole, in as many parts as they need log lines, or that there were none.</summary>
    public static IReadOnlyList<string> InParts(string? said)
    {
        if (said is null) return [MessageText.Format(McpServersLogMessage.NotGiven)];
        if (string.IsNullOrWhiteSpace(said)) return [MessageText.Format(McpServersLogMessage.Blank)];

        List<string> parts = [];
        var part = new StringBuilder();
        foreach (Rune letter in OnOneLine(said).EnumerateRunes())
        {
            string shown = UnseenCharacter.Is(letter) ? $"[U+{letter.Value:X4}]" : letter.ToString();
            if (part.Length + shown.Length > MostInLine)
            {
                parts.Add($"{part}");
                part.Clear();
            }

            part.Append(shown);
        }

        return [.. parts, $"{part}"];
    }

    /// <summary>A schema whole, in as many parts as it needs log lines, or that there was none.</summary>
    public static IReadOnlyList<string> InParts(JsonElement? schema) =>
        InParts(schema is { } given ? OnOneLine(given) : null);

    /// <summary>The words as one log line holds them, cut when they are longer, or that there were none.</summary>
    public static string ForLog(string? said)
    {
        IReadOnlyList<string> parts = InParts(said);
        if (parts.Count == 1) return parts[0];

        var cut = new WordsCutHoles(parts[0], parts.Skip(1).Sum(part => part.Length));
        return MessageText.Format(McpServersLogMessage.WordsCut, cut);
    }

    /// <summary>A hint as a log line holds it: yes, no, or that it wasn't given.</summary>
    public static string ForLog(bool? hint) => MessageText.Format(hint switch
    {
        null => McpServersLogMessage.NotGiven,
        true => McpServersLogMessage.Yes,
        false => McpServersLogMessage.No,
    });
}
