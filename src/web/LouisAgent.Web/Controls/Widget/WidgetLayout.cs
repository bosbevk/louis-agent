namespace LouisAgent.Web.Controls.Widget;

/// <summary>
/// How the chat widget stands on a page (F134.3): in a corner, a button that opens a panel, as a bar at the foot of
/// the page with the box always there to type in, docked in a place its page gives it, beside the page (F164.2), or in
/// place, always open in a box its page draws (F185.2).
/// </summary>
/// <remarks>
/// One engine with a layout, as F134's design says (Louis: "we should have like chatwidget layout type"): the widget's
/// runner, its door and its tool calls are the same in both, and only what it draws differs. A site picks one where it
/// places the widget.
/// </remarks>
public enum WidgetLayout
{
    /// <summary>A button in a corner that opens a panel, as every site has had.</summary>
    Corner,

    /// <summary>A bar at the foot of the page, with the box always there.</summary>
    Bar,

    /// <summary>
    /// A panel in the place its page gives it, beside the page, opened when something asks and closed to give the
    /// place back (F164.2, Louis's pick C); below an extra-large screen it slides in from the side.
    /// </summary>
    Docked,

    /// <summary>
    /// A panel always open in the box its page draws it in (F185.2): at that box's size, with no round button and no
    /// buttons to fold or size it, since there is nothing to fold it to.
    /// </summary>
    InPlace
}
