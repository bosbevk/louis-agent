using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Web.Messages.Holes;

namespace LouisAgent.Web.Messages;

/// <summary>
/// What the framework's web says when a site is set up wrong, or when a page can send nothing more.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum WebErrorMessage
{
    [Description(
        """
        The site names the {Area} area, which plugs into the admin, but no admin frame. Add .Admin(layout) to its areas, with the site's admin layout.
        """)]
    [Holes(typeof(AdminAreaWithoutFrameHoles))]
    AdminAreaWithoutFrame,

    [Description(
        """
        The site registers {Service} as {Lifetime}, but it keeps what one person typed or opened, so each view needs its own. Register it with AddScoped, before AddSiteAreas.
        """)]
    [Holes(typeof(PartNotKeptPerViewHoles))]
    PartNotKeptPerView,

    [Description(
        """
        A theme's id is written into the page and its stylesheet, so it is lower-case letters, digits and hyphens only: '{Id}' is not.
        """)]
    [Holes(typeof(ThemeIdRefusedHoles))]
    ThemeIdRefused,

    [Description(
        """
        The comparison's row '{Topic}' has {Cells} cells, but the comparison has {Columns} columns: give the row one cell under each column.
        """)]
    [Holes(typeof(ComparisonRowShortHoles))]
    ComparisonRowShort,

    [Description(
        """
        You can't use that home or company any more. Load the page again to choose another.
        """)]
    ChoiceGone
}
