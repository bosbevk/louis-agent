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
/// before it. Only the drawing moves: the turn's blocks, and the history the model reads, keep the order they were
/// made in.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0105-the-guide-acts-on-the-page-through-a-tool-the-widget-hears.md">ADR 0105: the guide acts on the page through a tool the widget hears</seealso>
public static class CardsLast
{
    /// <summary>The blocks with the cards and the choices moved under the rest, their words kept in place.</summary>
    public static IEnumerable<Block> Of(IEnumerable<Block> blocks)
    {
        var all = WithoutWordsSaidAgain(blocks.ToList());
        return all.SelectMany(WordsOrWork).Concat(all.Where(IsCard));
    }

    /// <summary>
    /// The blocks without the words a model also wrote beside the call that carries them, so they are read once.
    /// </summary>
    private static List<Block> WithoutWordsSaidAgain(List<Block> all)
    {
        if (!all.Any(Carries)) return all;

        // The words after the turn's last call that carries none were written beside the answer the call carries.
        int lastOther = all.FindLastIndex(block => block.Kind == BlockKind.Tool && !Carries(block));
        return all.Where((block, at) => block.Kind != BlockKind.Text || at < lastOther).ToList();
    }

    /// <summary>A call that carries the answer's words.</summary>
    private static bool Carries(Block block) => CallWords.Of(block).Length > 0;

    /// <summary>A block that isn't a card as it is, and a card's own answer as words, if it carries one.</summary>
    private static IEnumerable<Block> WordsOrWork(Block block)
    {
        if (!IsCard(block)) return [block];
        string words = CallWords.Of(block);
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
