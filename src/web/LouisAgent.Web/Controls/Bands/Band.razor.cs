using LouisAgent.Web.Controls.Bands.Body;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Bands;

/// <summary>
/// One named area of a site's page (F117): a section with an id the framework insists on, a topic and the content. A
/// page made of bands has every area named, so the guide can send a visitor to one (the <c>site</c> pack's ShowPage)
/// and the section index lists them: the band puts itself on the page's list as it draws and takes itself off as it
/// goes (F118), so no site writes an index by hand.
/// </summary>
/// <remarks>
/// A required parameter where a site used to write an id by hand, or forget to (Louis: "all pages must have areas"):
/// the rule lives in the one place every band passes through, and a site's test on real pages stays as the proof.
/// The list is the frame's, reached by cascade, so a band drawn alone (a test, a page off the frame) still works and
/// simply isn't indexed.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0106-the-landing-is-a-business-website-from-the-framework.md">ADR 0106: the landing is a business website from the framework</seealso>
public partial class Band : IDisposable
{
    /// <summary>The page's list of areas, from the frame; none when the band is drawn outside a site's shell.</summary>
    [CascadingParameter] public PageAreas? Areas { get; set; }

    /// <summary>The area's name, in words: what a link or the guide names it by.</summary>
    [Parameter, EditorRequired] public string Id { get; set; } = "";

    /// <summary>
    /// The small mono label over the band's content; none for a band that is a strip or a closing call.
    /// </summary>
    [Parameter] public string? Topic { get; set; }

    /// <summary>
    /// The index's word for this band when the topic is too long for the margin; else the topic, else the id.
    /// </summary>
    [Parameter] public string? Short { get; set; }

    /// <summary>The site's own classes for this band's look, after <c>band</c>; none for a plain band.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// A mark over the topic, such as the site's orb opening its first page; none for every other band. It is
    /// drawing only, so a screen reader skips it.
    /// </summary>
    /// <remarks>
    /// A named slot (Blazor's templated component, a second <see cref="RenderFragment"/>), as <c>CornerLink</c> and
    /// the site's frame take theirs: the band knows nothing of what the mark is, so no section learns of the orb, and
    /// the mark stays inside the section it opens (Louis's pick A of three, 2026-11-22).
    /// </remarks>
    [Parameter] public RenderFragment? Mark { get; set; }

    /// <summary>The band's content, under the topic.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The band's heading, its first words in the theme's colour; none for a band that writes its own.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>The summary under the heading, in Markdown (ADR 0125); none for a band without one.</summary>
    [Parameter] public string? Summary { get; set; }

    /// <summary>A quiet line after the band's content, in Markdown, such as a link to more; none by default.</summary>
    [Parameter] public string? Note { get; set; }

    /// <summary>
    /// The id of the section this band is a part of (F169.2), such as one family of the Overview's whole; none for a
    /// band that is a section of its own. A part's title is the section's h3, not an h2 of its own.
    /// </summary>
    [Parameter] public string? PartOf { get; set; }

    /// <summary>
    /// Whether the frame may page the band sideways when it holds more than a screen (F118); a band whose content is
    /// one piece, such as a demo that plays, says false and stays whole (F122).
    /// </summary>
    [Parameter] public bool Paged { get; set; } = true;

    /// <summary>
    /// How the band's content stands (F185.2): at its own height by default, or filling the band's height, as a guide
    /// in a place of its own does.
    /// </summary>
    [Parameter] public BandBody Body { get; set; }

    /// <summary>The section's mark for the frame's module: present only on a band that stays whole.</summary>
    private string? Whole => Paged ? null : "";

    /// <summary>The section's classes: always a band, then how its body stands, then the site's.</summary>
    private string Classes => string.Join(' ', new[] { "band", BodyClass, Class?.Trim() }.Where(IsNamed));

    /// <summary>
    /// The classes a body that fills wears, its parts in one column by Bootstrap's own classes (ADR 0085); none for
    /// one at its own height.
    /// </summary>
    private string? BodyClass => Body == BandBody.Fill ? "is-filled d-flex flex-column" : null;

    /// <summary>Whether a class is there to write.</summary>
    private static bool IsNamed(string? name) => !string.IsNullOrWhiteSpace(name);

    /// <summary>Puts the band on the page's list, by its short label, its topic or its id.</summary>
    protected override void OnParametersSet() => Areas?.Add(Id, Short ?? Topic ?? Id);

    /// <summary>Takes the band off the list when its page goes.</summary>
    public void Dispose() => Areas?.Remove(Id);
}
