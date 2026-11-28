using LouisAgent.Web.Controls.Site.Showroom;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Components.Site.Showroom.Mock.Places;

/// <summary>
/// A card on a mocked business's website (F127.1): a room, a dish, an area of practice, with its title, a note such as
/// its price, and a few words, at its own address on the business's site (<c>/rooms/garden</c>), so the business's
/// agent can show it.
/// </summary>
public partial class MockCard
{
    /// <summary>Its address on the business's site: <c>/rooms/garden</c>.</summary>
    [Parameter, EditorRequired]
    public string Path { get; set; } = "";

    /// <summary>Its title: "The garden room".</summary>
    [Parameter, EditorRequired]
    public string Title { get; set; } = "";

    /// <summary>A note beside the title, such as its price; none for a card without one.</summary>
    [Parameter]
    public string? Note { get; set; }

    /// <summary>A real photo of it, from the site's own address; none for a card of words alone.</summary>
    [Parameter]
    public string? Photo { get; set; }

    /// <summary>Its few words; none for a card of a title and a note alone.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The place the mock's agent showed, handed down by the mock.</summary>
    /// <summary>
    /// A page of its own the card opens (F127.2), by its address: <c>/practice/wills</c>; none for a card that's all
    /// there is.
    /// </summary>
    [Parameter]
    public string? Opens { get; set; }

    /// <summary>The mock the card is on, which goes to the page it opens; none outside a mock.</summary>
    [CascadingParameter]
    private SiteMock? Mock { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>The site's words, or the English ones.</summary>
    private ShowroomText Text => Services.GetService<ShowroomText>() ?? new ShowroomText();

    /// <summary>Opens the card's page, as a visitor's click.</summary>
    private Task OpenAsync() =>
        Opens is not null && Mock is not null ? Mock.GoAsync(Opens) : Task.CompletedTask;

    [CascadingParameter(Name = SiteMock.ShownPlace)]
    public string? Shown { get; set; }

    /// <summary>A card, with its photo when it has one, pressed when it is the place its agent showed.</summary>
    private string Classes => string.Join(' ', ClassNames());

    /// <summary>The press that opens a card's own page, with its arrow.</summary>
    private string ReadMore => $"{Text.ReadMore} →";
    /// <summary>The card's class names, one at a time.</summary>
    private IEnumerable<string> ClassNames()
    {
        yield return "mock-card";
        if (Photo is not null) yield return "has-photo";
        if (Shown == Path) yield return "is-shown";
    }
}
