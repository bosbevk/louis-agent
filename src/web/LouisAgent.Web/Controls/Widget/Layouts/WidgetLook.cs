using LouisAgent.Web.Controls.Site.Slides;

namespace LouisAgent.Web.Controls.Widget.Layouts;

/// <summary>
/// What the chat widget adds to its own classes for its layout (F164.2): the bar its own, the corner open or not as it
/// always was, and docked a panel in its page's place, beside the page, that slides in from the side below an
/// extra-large screen, with a button only there to open it, and in place (F185.2) always open in its page's box, with
/// no button at all. While the guide in place has folded the guide, the others all stand as the corner's button.
/// </summary>
/// <remarks>
/// Ask the type (ADR 0123): what a layout adds is known here once, never worked out in the widget's markup, which
/// keeps each element's own class so its styles are seen to land on it. Docked is Bootstrap's responsive offcanvas,
/// <c>offcanvas-xl</c>, which stands in place from an extra-large screen and slides in below it, so no style of ours
/// writes a breakpoint (ADR 0085).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0085-styles-are-written-in-sass.md">ADR 0085: styles are written in Sass</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class WidgetLook
{
    /// <summary>
    /// How the widget stands on the page in view. In place it always stands in its box. While the guide is folded
    /// (F185.2) every other way is the corner's button, so a bar is never under the guide in place, the guide twice on
    /// one screen. The bar folds into the corner's button on a page of slides too (FX247), so a slide has the whole
    /// screen; else each stands as the site placed it.
    /// </summary>
    /// <remarks>A switch on the shape, read like a table, the first arm that fits winning (ADR 0051).</remarks>
    public static WidgetLayout On(WidgetLayout layout, PageLayout page, bool folded) => (layout, page, folded) switch
    {
        (WidgetLayout.InPlace, _, _) => WidgetLayout.InPlace,
        (_, _, true) => WidgetLayout.Corner,
        (WidgetLayout.Bar, PageLayout.Slides, _) => WidgetLayout.Corner,
        _ => layout
    };

    /// <summary>What the widget adds for its layout, and whether it is open.</summary>
    public static string StateOf(WidgetLayout layout, bool open) => layout switch
    {
        WidgetLayout.Bar => "is-bar",
        WidgetLayout.Docked => open ? "is-docked is-open" : "is-docked",
        WidgetLayout.InPlace => "is-in-place is-open",
        _ => open ? "is-open" : ""
    };

    /// <summary>
    /// What the open panel adds: docked, its place and Bootstrap's offcanvas; in place, its box, whatever size the
    /// visitor gave a panel elsewhere; else the visitor's size.
    /// </summary>
    public static string PanelOf(WidgetLayout layout, ChatWindowSize size) => layout switch
    {
        WidgetLayout.Docked => "is-docked offcanvas-xl offcanvas-end show",
        WidgetLayout.InPlace => "is-in-place",
        _ => size.ClassesOf("").Trim()
    };

    /// <summary>What the round button adds: docked, it is there only where the page has no room beside it.</summary>
    public static string ButtonOf(WidgetLayout layout) => layout == WidgetLayout.Docked
        ? "d-xl-none position-fixed bottom-0 end-0 m-3"
        : "";

    /// <summary>
    /// Whether the folded button wears the agent's mark instead of the chat glyph: docked, it is the agent's own way in
    /// on a narrow screen, so it shows who it is; the corner keeps the glyph other sites fold their chat to.
    /// </summary>
    public static bool ButtonWearsMark(WidgetLayout layout) => layout == WidgetLayout.Docked;

    /// <summary>
    /// Whether the panel offers minimise and maximise: docked and in place, its size is its place's.
    /// </summary>
    public static bool HasWindowButtons(WidgetLayout layout) =>
        layout is not (WidgetLayout.Docked or WidgetLayout.InPlace);

    /// <summary>
    /// Whether the panel has a close: in place it is always open, and with no round button there is nothing to open
    /// it again.
    /// </summary>
    public static bool HasCloseButton(WidgetLayout layout) => layout != WidgetLayout.InPlace;

    /// <summary>
    /// Whether the panel stands open whatever the kept guide says: in place it does, and it never changes the open
    /// state the site's other widget shares.
    /// </summary>
    public static bool IsAlwaysOpen(WidgetLayout layout) => layout == WidgetLayout.InPlace;
}
