using LouisAgent.Web.Chats.Calls.Forms;

namespace LouisAgent.Web.Chats.Calls;

/// <summary>
/// An answer's blocks in the order the chat draws them: its words and work as they came, then the cards it drew and
/// the choices it offered, in their own order, so the cards always sit under the words that explain them. The answer
/// an Offer or an AskFor call carries is words, drawn at the call's place among them.
/// </summary>
/// <remarks>
/// A model sometimes draws a card before it writes, and the chat should read right whatever it does. The words of a
/// choice or a form travel in its call (ADR 0105), so they are drawn from its input, never from text a model wrote
/// before it, unless that text already says all of them. Only the drawing moves: the turn's blocks, and the history
/// the model reads, keep the order they were made in.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0105-the-guide-acts-on-the-page-through-a-tool-the-widget-hears.md">ADR 0105: the guide acts on the page through a tool the widget hears</seealso>
public static class CardsLast
{
    /// <summary>The blocks with the cards and the choices moved under the rest, their words kept in place.</summary>
    public static IEnumerable<Block> Of(IEnumerable<Block> blocks)
    {
        var all = blocks.ToList();

        // The words after the turn's last call that carries none were written beside the answer a call carries.
        // When one holds the other it is the answer said twice, and the fuller one is drawn; else both are.
        int lastOther = all.FindLastIndex(block => block.Kind == BlockKind.Tool && !Carries(block));
        string beside = string.Concat(all.Where((block, at) => at > lastOther && block.Kind == BlockKind.Text)
            .Select(block => block.Text));
        string carried = string.Concat(all.Select(CallWords.Of));
        bool besideHoldsIt = Holds(beside, carried);
        var kept = !besideHoldsIt && Holds(carried, beside)
            ? all.Where((block, at) => at <= lastOther || block.Kind != BlockKind.Text).ToList()
            : all;

        return kept.SelectMany(block => WordsOrWork(block, !besideHoldsIt)).Concat(kept.Where(IsCard));
    }

    /// <summary>A call that carries the answer's words.</summary>
    private static bool Carries(Block block) => CallWords.Of(block).Length > 0;

    /// <summary>Whether a text already says all of another, its spacing aside.</summary>
    private static bool Holds(string text, string part) =>
        Plain(text).Contains(Plain(part), StringComparison.Ordinal);

    /// <summary>A text's words with one space between each.</summary>
    private static string Plain(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A block that isn't a card as it is, and a card's own answer as words, where it is drawn.</summary>
    private static IEnumerable<Block> WordsOrWork(Block block, bool drawsTheCallsWords)
    {
        if (!IsCard(block)) return [block];
        string words = drawsTheCallsWords ? CallWords.Of(block) : "";
        if (words.Length == 0) return [];
        var said = new Block
        {
            Kind = BlockKind.Text,
            Text = words
        };
        return [said];
    }

    /// <summary>A call the chat draws as a card: a ShowCard, an Offer or an AskFor.</summary>
    private static bool IsCard(Block block) =>
        block.Kind == BlockKind.Tool && block.ToolName is CardCall.Tool or OfferCall.Tool or AskForCall.Tool;
}
