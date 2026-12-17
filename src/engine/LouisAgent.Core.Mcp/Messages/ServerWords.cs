using System.Globalization;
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
    private const int MostInLog = 2000;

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

    /// <summary>The words as a log line holds them, or that there were none.</summary>
    public static string ForLog(string? said)
    {
        if (string.IsNullOrWhiteSpace(said)) return MessageText.Format(McpServersLogMessage.NotGiven);

        string line = OnOneLine(said);
        var shown = new StringBuilder();
        int read = 0;
        foreach (Rune letter in line.EnumerateRunes())
        {
            if (read + letter.Utf16SequenceLength > MostInLog) break;

            read += letter.Utf16SequenceLength;
            shown.Append(IsUnseen(letter) ? $"[U+{letter.Value:X4}]" : letter.ToString());
        }

        if (read == line.Length) return $"{shown}";

        var cut = new WordsCutHoles($"{shown}", line.Length - read);
        return MessageText.Format(McpServersLogMessage.WordsCut, cut);
    }

    /// <summary>A schema as a log line holds it, or that there was none.</summary>
    public static string ForLog(JsonElement? schema) => ForLog(schema is { } given ? OnOneLine(given) : null);

    /// <summary>A hint as a log line holds it: yes, no, or that it wasn't given.</summary>
    public static string ForLog(bool? hint) => MessageText.Format(hint switch
    {
        null => McpServersLogMessage.NotGiven,
        true => McpServersLogMessage.Yes,
        false => McpServersLogMessage.No,
    });

    /// <summary>
    /// Whether a character shows nothing, or changes how the ones around it show, as a terminal's escape and a mark
    /// that turns the reading direction do.
    /// </summary>
    private static bool IsUnseen(Rune letter) => Rune.GetUnicodeCategory(letter) is UnicodeCategory.Control
        or UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned;
}
