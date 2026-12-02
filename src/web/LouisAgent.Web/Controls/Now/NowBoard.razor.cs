using LouisAgent.Abstractions.Words;
using LouisAgent.Web.Controls.Lists;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Controls.Tiles;
using LouisAgent.Web.Now;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Now;

/// <summary>
/// What we are busy with and what landed lately, drawn from a now report: the busy work as tiles, each with its badge,
/// its id and the day it was last worked on and a bar for its parts, beside what shipped, newest day first, each
/// day's headlines and its chips, and under both where it's going, the roadmap's milestones as numbered steps. On a
/// page that asks, each of the three parts has its own address. In a band it draws only the first three tiles, in a
/// row, as a taste of the page.
/// </summary>
/// <remarks>
/// Composite, in Razor, as <see cref="TileRow"/> and <see cref="History.Timeline"/> are: the board only lays out the
/// report, and the framework's tile, timeline, tags and steps draw each piece, so the board's look is theirs and a
/// theme reaches it without the board naming one. Its two columns are Bootstrap's grid, side by side on a wide screen
/// and one under the other on a phone, busy first, with the milestones across the whole width under them. What
/// shipped stands in the surface tool's tray, so a theme with depth draws it as one card and one without leaves it on
/// the page. A part's address is its section's id after the page's own, as every place on a page has one, so a link
/// or the guide can open the page on what shipped.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0107-every-section-has-an-address.md">ADR 0107: every section has an address</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public partial class NowBoard
{
    /// <summary>How many busy tiles a band shows, one row of them.</summary>
    private const int TilesInABand = 3;

    /// <summary>The look of an id beside its words: small and quiet, in the code face.</summary>
    private const string IdClasses = "font-monospace text-body-tertiary small";

    /// <summary>The busy part's id, the last word of its address, as in <c>/now/busy</c>.</summary>
    public const string BusyPlace = "busy";

    /// <summary>The shipped part's id, the last word of its address, as in <c>/now/shipped</c>.</summary>
    public const string ShippedPlace = "shipped";

    /// <summary>The milestones' id, the last word of their address, as in <c>/now/ahead</c>.</summary>
    public const string AheadPlace = "ahead";

    /// <summary>The report to draw, as the site's host read it.</summary>
    [Parameter, EditorRequired] public NowReport Report { get; set; } = default!;

    /// <summary>Whether the board stands in another page's band, showing only the first three busy tiles.</summary>
    [Parameter] public bool InABand { get; set; }

    /// <summary>The words the board says: a site's own, or none for the framework's.</summary>
    [Parameter] public PartWords<NowPart, string>? Words { get; set; }

    /// <summary>Whether each part of the board is a place with its own address on the page.</summary>
    [Parameter] public bool PartsHaveAddresses { get; set; }

    /// <summary>
    /// A part's id when its page asked for one. A band shows only a taste of the busy work, so none of its parts
    /// claims an address: the band's own section is the place.
    /// </summary>
    private string? PlaceOf(string place) => PartsHaveAddresses && !InABand ? place : null;

    /// <summary>What the board says: the site's words when it gave some, else the framework's.</summary>
    private PartWords<NowPart, string> Said => Words ?? NowWords.Words;

    /// <summary>The busy heading, naming the milestone the work belongs to when the report has one.</summary>
    private string BusyTitle => NowWords.SayBusyTitle(Said, Report.CurrentMilestone);

    /// <summary>The busy work the board shows as tiles: all of it, or the first few in a band.</summary>
    private IEnumerable<BusyItem> BusyTiles => InABand ? Report.Busy.Take(TilesInABand) : Report.Busy;

    /// <summary>What shipped, the newest day first, whatever order the report holds the days in.</summary>
    private IEnumerable<ShippedDay> ShippedDays => Report.Shipped.OrderByDescending(day => day.Day);

    /// <summary>The roadmap's milestones as numbered steps, in the roadmap's order, whatever the report's.</summary>
    private IReadOnlyList<Step> Milestones =>
        Report.Milestones.OrderBy(milestone => milestone.Number)
            .Select(milestone => NowWords.SayMilestone(Said, milestone)).ToList();

    /// <summary>Where it's going shows on the whole board only, and only when the roadmap has a milestone.</summary>
    private bool ShowsMilestones => !InABand && Report.Milestones.Count > 0;

    /// <summary>The busy column's width: half a wide screen beside what shipped, or the whole band.</summary>
    private string BusyColumn => InABand ? "col-12" : "col-12 col-lg-6";

    /// <summary>How many tiles stand side by side: one under the other in a column, a row of three in a band.</summary>
    private int TilesAcross => InABand ? TilesInABand : 1;

    /// <summary>
    /// A busy tile's parts bar, which says the same as its badge to a screen reader. A piece that names no parts
    /// draws no bar, so its words are never read.
    /// </summary>
    private PartsProgress PartsOf(BusyItem item) => new(item.PartsIn, item.PartsPlanned, BadgeOf(item) ?? "");

    /// <summary>
    /// A busy tile's badge, in the board's words, or none when the piece has neither parts nor a phase.
    /// </summary>
    private string? BadgeOf(BusyItem item) => NowWords.SayBadge(Said, item);

    /// <summary>The words after a busy tile's id, in the board's words, or none when it had no work lately.</summary>
    private string? LastWorkedOnOf(BusyItem item) => NowWords.SayLastWorkedOn(Said, item);
}
