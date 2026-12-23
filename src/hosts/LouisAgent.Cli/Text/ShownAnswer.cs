using System.Diagnostics.CodeAnalysis;
using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Guardrails.Messages;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes.Screen;

namespace LouisAgent.Cli.Text;

/// <summary>
/// The one line of a tool's answer you see. What came from outside stands after a label of the chat's own, so it can't
/// pass for the chat's words.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal static class ShownAnswer
{
    /// <summary>How core marks outside text for the model: an opening line, the text, a closing line.</summary>
    private static readonly string Marked = MessageText.Template(GuardrailToolMessage.OutsideTextFramed);

    /// <summary>How the opening line starts, up to the first part that differs from one text to the next.</summary>
    private static readonly string OpeningTag = Marked[..Marked.IndexOf('{')];

    /// <summary>How the closing line starts, up to the same.</summary>
    private static readonly string ClosingTag = Marked[(Marked.LastIndexOf('\n') + 1)..Marked.LastIndexOf('{')];

    /// <summary>
    /// The first line of the answer. With text from outside in it, that is the engine's own line before the text, if
    /// there is one, then the label and the first line of the text that isn't blank.
    /// </summary>
    public static string ReadLineOf(string? answer)
    {
        string text = answer ?? string.Empty;
        if (!TryFindOutside(text, out string? before, out string? inside)) return ReadFirstLine(text);

        string firstLine = inside.Split('\n').FirstOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? string.Empty;
        var outside = new OutsideAnswerHoles(firstLine.Trim());
        return $"{ReadFirstLine(before)} {MessageText.Format(CliUserText.OutsideAnswer, outside)}".Trim();
    }

    /// <summary>The outside text in an answer, and what stands before it; none when its two tags aren't whole.</summary>
    private static bool TryFindOutside(string answer, [NotNullWhen(true)] out string? before,
        [NotNullWhen(true)] out string? inside)
    {
        before = inside = null;
        int opening = FindLine(answer, OpeningTag, from: 0);
        if (opening < 0) return false;

        // Core disarms every tag inside the text, so the first closing one is the text's real end.
        int closing = FindLine(answer, ClosingTag, from: opening);
        if (closing < 0) return false;

        // What follows the closing line, such as who answered, is the engine's note to the model.
        int end = answer.IndexOf('\n', closing);
        string marked = end < 0 ? answer[opening..] : answer[opening..end];
        if (!OutsideText.TryReadInside(marked, out inside)) return false;

        before = answer[..opening];
        return true;
    }

    /// <summary>Where the first line that starts with this tag starts; below zero when none does.</summary>
    private static int FindLine(string text, string tag, int from) =>
        // One line break put in front finds a tag on the very first line too, and leaves each place where it was.
        $"\n{text}".IndexOf($"\n{tag}", from, StringComparison.Ordinal);

    /// <summary>The first line of a text, trimmed; nothing when it has none.</summary>
    private static string ReadFirstLine(string text) => text.Split('\n', 2)[0].Trim();
}
