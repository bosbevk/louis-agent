using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Pages;
using LouisAgent.Api.Messages.Holes.Places;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Prompts;

/// <summary>
/// The page the visitor is reading as one block of the prompt: where they are, what the page says, cut with a note
/// past the host's length, enough for a site's page but not a book, its areas, its links and the section on their
/// screen with the card open there. A later message from the same page carries only the section on their screen, or
/// nothing.
/// </summary>
internal static class PageBlock
{
    /// <summary>
    /// The page as one block, its words cut at the host's page length, then the part of the site it is in and the
    /// piece the visitor selected; a page without words is a later message's, only the section in view, and the two
    /// lines stand alone when there is none.
    /// </summary>
    public static string Of(PageRequest page, ApiLimits limits)
    {
        string block = (page.Text ?? "").Length == 0 ? InViewOnly(page) : Whole(page, limits);
        string after = $"{FocusOf(page)}{SelectedOf(page)}";
        return block.Length == 0 ? after.TrimStart('\n') : $"{block}{after}";
    }

    /// <summary>The piece the visitor selected, as a line; nothing when none is.</summary>
    private static string SelectedOf(PageRequest page)
    {
        if (page.Selected is not { Id: { Length: > 0 } id } piece) return "";
        var selected = new PageSelectedHoles(id, piece.Heading ?? "");
        return MessageText.Format(ApiModelText.PageSelected, selected);
    }

    /// <summary>
    /// The whole page: where the visitor is, what it says, cut with a note past the host's page length, its places.
    /// </summary>
    private static string Whole(PageRequest page, ApiLimits limits)
    {
        string text = page.Text!;
        int longest = limits.PageCharacters;
        string shown = text.Length <= longest ? text : text[..longest];
        var reading = new PageHoles(page.Url ?? "", page.Title ?? "", shown, AreasOf(page), LinksOf(page),
            InViewOf(page));
        string block = MessageText.Format(ApiModelText.Page, reading);
        if (text.Length <= longest) return block;
        var cut = new PageTruncatedHoles(Count(longest), Count(text.Length));
        return $"{block}{MessageText.Format(ApiModelText.PageTruncated, cut)}";
    }

    /// <summary>The part of the site the page is in, as a line; nothing when the site names none.</summary>
    private static string FocusOf(PageRequest page)
    {
        if (string.IsNullOrWhiteSpace(page.Focus)) return "";
        var part = new PageFocusHoles(page.Focus.Trim());
        return MessageText.Format(ApiModelText.PageFocus, part);
    }

    /// <summary>A later message's page: the section on the visitor's screen and the address, or nothing.</summary>
    private static string InViewOnly(PageRequest page)
    {
        if (page.InView is not { Id: { Length: > 0 } id } inView) return "";
        var onScreen = new PageInViewOnlyHoles(page.Url ?? "", id, inView.Heading ?? "", OpenOf(page));
        return MessageText.Format(ApiModelText.PageInViewOnly, onScreen);
    }

    /// <summary>
    /// The card open on the visitor's screen as a line, so "this" is the card they opened and not one the guide
    /// opened earlier; nothing when no card is open.
    /// </summary>
    private static string OpenOf(PageRequest page)
    {
        if (page.Open is not { Id: { Length: > 0 } id } open) return "";
        var card = new PageCardOpenHoles(id, open.Heading ?? "");
        return MessageText.Format(ApiModelText.PageCardOpen, card);
    }

    /// <summary>The section on the visitor's screen as a line after the areas, nothing when none is named.</summary>
    private static string InViewOf(PageRequest page)
    {
        if (page.InView is not { Id: { Length: > 0 } id } inView) return "";
        var onScreen = new PageInViewHoles(id, inView.Heading ?? "", page.Url ?? "", OpenOf(page));
        return MessageText.Format(ApiModelText.PageInView, onScreen).TrimEnd();
    }

    /// <summary>
    /// The page's named places as lines of "address heading" after the text, each its own address (ADR 0107), nothing
    /// when the page lists none.
    /// </summary>
    private static string AreasOf(PageRequest page)
    {
        var areas = (page.Areas ?? []).Where(area => !string.IsNullOrWhiteSpace(area.Id)).ToList();
        if (areas.Count == 0) return "";
        var places = new PageAreasHoles(Lines(areas));
        return MessageText.Format(ApiModelText.PageAreas, places);
    }

    /// <summary>
    /// The page's links as lines of "address words" after its areas, so the guide can open where a link on the
    /// visitor's screen leads; nothing when the page has none.
    /// </summary>
    private static string LinksOf(PageRequest page)
    {
        var links = (page.Links ?? []).Where(link => !string.IsNullOrWhiteSpace(link.Id)).ToList();
        if (links.Count == 0) return "";
        var leads = new PageLinksHoles(Lines(links));
        return MessageText.Format(ApiModelText.PageLinks, leads);
    }

    /// <summary>Each place as one "address words" line, which a visitor's message is measured by too.</summary>
    internal static string Lines(IEnumerable<PageAreaRequest> places) =>
        string.Join("\n", places.Select(place => $"{place.Id} {place.Heading}".TrimEnd()));

    /// <summary>A count of characters as the model reads it: 6,000.</summary>
    private static string Count(int chars) => chars.ToString("N0", CultureInfo.InvariantCulture);
}
