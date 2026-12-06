namespace LouisAgent.Abstractions.Tools.Answers;

/// <summary>
/// The text a model wrote beside the call that carries its answer, and that answer, so the chat and the evals read the
/// answer once when it was said twice, and lose nothing when the text says more.
/// </summary>
/// <param name="Text">The text written after the turn's last call that carries no answer.</param>
/// <param name="Carried">The answer the turn's calls carry, in <see cref="EndsTurnAttribute.Answer"/>.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0105-the-guide-acts-on-the-page-through-a-tool-the-widget-hears.md">ADR 0105: the guide acts on the page through a tool the widget hears</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record AnswerBeside(string Text, string Carried)
{
    /// <summary>
    /// The share of the shorter one's words the other also has, from which the two are one answer said twice: a
    /// paraphrase scores above it, a closing line beside a whole answer below.
    /// </summary>
    public const double SaidTwiceShare = 0.6;

    /// <summary>
    /// What the person reads: the one with more words when the two say the same, the call's on a tie, else both.
    /// </summary>
    public AnswerKept Kept
    {
        get
        {
            var text = WordsOf(Text);
            var carried = WordsOf(Carried);
            if (text.Count == 0) return AnswerKept.Carried;
            if (carried.Count == 0) return AnswerKept.Text;

            var (fewer, more) = text.Count <= carried.Count ? (text, carried) : (carried, text);
            double shared = (double)fewer.Count(more.Contains) / fewer.Count;
            if (shared < SaidTwiceShare) return AnswerKept.Both;
            return text.Count > carried.Count ? AnswerKept.Text : AnswerKept.Carried;
        }
    }

    /// <summary>A text's distinct words: each run of letters and digits, in lower case.</summary>
    private static HashSet<string> WordsOf(string text)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        int start = -1;
        for (int at = 0; at <= text.Length; at++)
        {
            bool inWord = at < text.Length && char.IsLetterOrDigit(text[at]);
            if (inWord && start < 0) start = at;
            if (inWord || start < 0) continue;

            // A word ends here: keep it, and look for the next.
            words.Add(text[start..at].ToLowerInvariant());
            start = -1;
        }

        return words;
    }
}
