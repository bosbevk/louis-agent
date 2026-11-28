using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Search;

/// <summary>
/// The button that opens a <see cref="SearchDialog"/>: shaped as a box, so it reads as a search, its words and its
/// shortcut, Ctrl+K or Cmd+K, at its end.
/// </summary>
public partial class SearchButton
{
    /// <summary>What the button says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Told when it is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>The button on the page, for the page to give it the focus back when the window closes.</summary>
    public ElementReference Element { get; private set; }
}
