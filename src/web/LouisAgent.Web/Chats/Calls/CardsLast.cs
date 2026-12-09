using LouisAgent.Abstractions.Tools.Answers;
using LouisAgent.Web.Chats.Calls.Forms;

namespace LouisAgent.Web.Chats.Calls;

/// <summary>
/// An answer's blocks in the order the chat draws them: its words and work as they came, then the cards it drew and
/// the choices it offered, in their own order, so the cards always sit under the words that explain them. The answer
/// an Offer or an AskFor call carries is words, drawn at the call's place among them.
/// </summary>
/// <remarks>
/// A model sometimes draws a card before it writes, and the chat should read right whatever it does. The words of a
/// choice or a form travel in its call (ADR 0142), so they are drawn from its input, never from text a model wrote
/// before it, unless that text already says all of them. Only the drawing moves: the turn's blocks, and the history
/// the model reads, keep the order they were made in.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0142-words-the-visitor-must-read-travel-in-the-call.md">ADR 0142: words the visitor must read exactly travel in the call</seealso>
public static class CardsLast
{
    /// <summary>The blocks with the cards and the choices moved under the rest, their words kept in place.</summary>
    public static IEnumerable<Block> Of(IEnumerable<Block> blocks)
    {
        var all = blocks.ToList();

        // The words after the turn's last call that did other work were written beside the answer a call carries, and
        // when they say it again only the fuller is drawn.
        int lastOther = AnswerBeside.FindLastWork([.. all.Select(PartOf)]);
        string text = string.Concat(all.Where((block, at) => at > lastOther && block.Kind == BlockKind.Text)
            .Select(block => block.Text));
        var beside = new AnswerBeside(text, string.Concat(all.Select(CallWords.Of)));
        var kept = beside.Kept;
        var drawn = kept == AnswerKept.Carried
            ? all.Where((block, at) => at <= lastOther || block.Kind != BlockKind.Text).ToList()
            : all;

        return drawn.SelectMany(block => WordsOrWork(block, kept != AnswerKept.Text)).Concat(drawn.Where(IsCard));
    }

    /// <summary>What a block is to the answer: words, a refused call, a call with the words, or other work.</summary>
    private static AnswerPart PartOf(Block block)
    {
        if (block.Kind != BlockKind.Tool) return AnswerPart.Words;
        if (block.ToolFailed) return AnswerPart.Refused;
        return CallWords.Of(block).Length > 0 ? AnswerPart.Carries : AnswerPart.Work;
    }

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
