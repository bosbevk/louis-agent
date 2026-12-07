using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Oversized;

namespace LouisAgent.Core.Agent.Turns.Guards;

/// <summary>
/// What a summary of an oversized tool result holds: one line on what the tool returned, and the facts its output says
/// or shows, each in the third person. One that speaks to someone instead is not used.
/// </summary>
/// <remarks>
/// Specification (Evans and Fowler): whether a summary is fit is a rule asked of the record itself, so the guard that
/// reads one only asks, and the rule is tested on its own. It reads words with plain string methods (ADR 0057).
/// </remarks>
/// <param name="Output">One line on what the tool returned.</param>
/// <param name="Facts">Each one thing the output says or shows.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
internal sealed record ToolOutputSummary(
    [property: Description("One line on what the tool returned, such as The page /pricing or A diff of 12 files.")]
    string Output,
    [property: Description("Each one thing the output says or shows, in the third person.")]
    IReadOnlyList<string> Facts)
{
    /// <summary>
    /// The words a line opens with when it speaks to someone instead of reporting: a greeting, a yes, an offer, a word
    /// about itself or the person.
    /// </summary>
    private static readonly HashSet<string> SpeakerOpenings =
    [
        "hi", "hello", "hey", "thanks", "thank", "sure", "certainly", "absolutely", "great", "okay", "ok", "yes", "here",
        "here's", "let", "let's", "i", "i'm", "i'll", "i've", "i'd", "we", "we'll", "we've", "you", "you'll", "you're",
        "you've", "your", "would", "please"
    ];

    /// <summary>The words of a speaker talking about itself, wherever they stand in a line.</summary>
    private static readonly HashSet<string> FirstPerson = ["I", "I'm", "I'll", "I've", "I'd"];

    /// <summary>What separates words: spaces and every mark but the apostrophe, which belongs to its word.</summary>
    private static readonly char[] Separators =
        [' ', '\t', '\r', '\n', ',', '.', '!', '?', ':', ';', '(', ')', '[', ']', '"', '“', '”'];

    /// <summary>Why this summary can't be used; none when it can.</summary>
    internal SummaryFault? Fault()
    {
        if (Facts is not { Count: > 0 }) return SummaryFault.NoFacts;
        if (string.IsNullOrWhiteSpace(Output) || Facts.Any(string.IsNullOrWhiteSpace)) return SummaryFault.BlankField;
        if (Speaks(Output) || Facts.Any(Speaks)) return SummaryFault.Speaks;
        return null;
    }

    /// <summary>The summary as the agent reads it: the line on the output, then each fact on its own line.</summary>
    internal string Text()
    {
        string facts = string.Join('\n', Facts.Select(Fact));
        var laidOut = new SummaryLaidOutHoles(Output, facts);
        return MessageText.Format(AgentToolMessage.SummaryLaidOut, laidOut);
    }

    /// <summary>One fact on its line.</summary>
    private static string Fact(string fact)
    {
        var line = new SummaryFactHoles(fact);
        return MessageText.Format(AgentToolMessage.SummaryFact, line);
    }

    /// <summary>Whether a line speaks to someone: it opens as a speaker does, or says I anywhere.</summary>
    private static bool Speaks(string line)
    {
        // A curly apostrophe is the same word as a straight one: I’m is I'm.
        string[] words = line.Replace('’', '\'').Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return false;
        return SpeakerOpenings.Contains(words[0].ToLowerInvariant()) || words.Any(FirstPerson.Contains);
    }
}
