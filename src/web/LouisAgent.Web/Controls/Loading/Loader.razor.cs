using LouisAgent.Choices;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Loading;

/// <summary>
/// What a page shows while it waits for something: the outline of what is coming, in the shape the page names, so
/// the page keeps its height and a visitor sees where the answer will land. A screen reader hears the page's words
/// once, as a status, and never the outline.
/// </summary>
/// <remarks>
/// A skeleton, with its shapes named on one control. The page picks a shape from <see cref="LoaderShape"/> and
/// writes no markup of its own, so every page that waits draws the same outline the same way, and a new kind of
/// wait is one new shape here rather than an outline copied onto each page.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public partial class Loader
{
    /// <summary>What the page is waiting for, in its own words, for a screen reader.</summary>
    [Parameter, EditorRequired] public string Words { get; set; } = "";

    /// <summary>The outline of what is coming.</summary>
    [Parameter] public LoaderShape Shape { get; set; } = LoaderShape.Lines;

    /// <summary>The shape's name on the page, which the styles read.</summary>
    private string ShapeName => Shape.Wire();

    /// <summary>Every shape but lines draws a card's window.</summary>
    private bool DrawsWindow => Shape is not LoaderShape.Lines;

    /// <summary>Every shape but a lone window draws lines of words.</summary>
    private bool DrawsLines => Shape is not LoaderShape.Window;

    /// <summary>
    /// A board's two parts stand side by side from a large screen, as the now board's do, and stack on a phone; a
    /// single part takes the whole width. Either way a column stacks its pieces with a gap between them.
    /// </summary>
    private string ColumnClasses => Shape is LoaderShape.Board ? $"col-12 col-lg-6 {Stack}" : $"col-12 {Stack}";

    /// <summary>Bootstrap's classes that stack a column's pieces, one under another, with a gap.</summary>
    private const string Stack = "d-flex flex-column gap-3";
}
