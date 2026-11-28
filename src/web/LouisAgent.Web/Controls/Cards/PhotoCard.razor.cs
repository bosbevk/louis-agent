using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Cards;

/// <summary>
/// A card with its photo, such as a room or a dish on a business's page: the photo running to its edges, its title,
/// a note such as its price, its words, and an action such as Read more. It is named by its place on the page, so an
/// agent can show it; a site's own class gives it a look of its own.
/// </summary>
public partial class PhotoCard
{
    /// <summary>The card's title, which also names its photo.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>A note under the title, such as a price; none for none.</summary>
    [Parameter] public string? Note { get; set; }

    /// <summary>Its photo's address; none for a card of words alone.</summary>
    [Parameter] public string? Photo { get; set; }

    /// <summary>Its place on the page, by which an agent shows it; none for none.</summary>
    [Parameter] public string? Place { get; set; }

    /// <summary>A site's own classes for the card, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Its words; none for none.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Its action, under its words; none for none.</summary>
    [Parameter] public RenderFragment? Action { get; set; }
}
