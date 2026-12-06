using LouisAgent.Web.Chats.Calls.Forms;

namespace LouisAgent.Web.Chats.Calls;

/// <summary>
/// The answer an Offer or an AskFor call carries for the visitor to read; none for any other block, or a call that
/// was refused or isn't whole yet.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0105-the-guide-acts-on-the-page-through-a-tool-the-widget-hears.md">ADR 0105: the guide acts on the page through a tool the widget hears</seealso>
public static class CallWords
{
    /// <summary>The words this call carries, or an empty text.</summary>
    public static string Of(Block block) => OfferCall.Of(block)?.Words ?? AskForCall.Of(block)?.Words ?? "";
}
