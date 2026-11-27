using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Sidebars;

/// <summary>A button in a sidebar: its main press, the box that opens a search, or a quiet press in its list.</summary>
public partial class SideButton
{
    /// <summary>What the button says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Which button it is.</summary>
    [Parameter] public SideButtonKind Kind { get; set; }

    /// <summary>Its icon's name in the theme's set; the search's is the search; none draws none.</summary>
    [Parameter] public string? Icon { get; set; }

    /// <summary>Its id on the page, for a script that finds it; none for none.</summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>Told when it is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>The button's look for its kind.</summary>
    private string Classes => Kind switch
    {
        SideButtonKind.Search => "side-search",
        SideButtonKind.Quiet => "side-link side-link-quiet",
        _ => "side-main"
    };
}
