using LouisAgent.Web.Controls.Site.Showroom;
using LouisAgent.Web.Controls.Widget.Pieces;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Components.Site.Showroom.Mock;

/// <summary>
/// The agent's widget on a mocked business's website (F127.1): where its customers would meet it, under a head in
/// the business's own brand. On a wide window it stands beside the website (F134.2), and on a narrow one across its
/// foot. A visitor can fold it to its head to see the whole website, or spread it over the website to read the
/// conversation (F127.2), as a chat window does.
/// </summary>
/// <remarks>
/// It is the framework's <see cref="ChatPanel"/>, which keeps its size and draws itself from it with the chat
/// window's own buttons, shared with the guide's widget; the widget gives it the business's brand and its Live tag.
/// </remarks>
public partial class MockWidget
{
    /// <summary>The business's mark, before the label; none for a business without one.</summary>
    [Parameter]
    public RenderFragment? Mark { get; set; }

    /// <summary>The widget's title: "The Bakery · ask us".</summary>
    [Parameter]
    public string Label { get; set; } = "";

    /// <summary>Whether a live agent answers in it, rather than a recording (F127.2).</summary>
    [Parameter]
    public bool Live { get; set; }

    /// <summary>The agent: its recorded chat, or a live one.</summary>
    [Parameter, EditorRequired]
    public RenderFragment ChildContent { get; set; } = null!;

    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>The showroom's words, the site's own when it has them.</summary>
    private ShowroomText Text => Services.GetService<ShowroomText>() ?? new ShowroomText();

    /// <summary>The tag a live agent's head wears; none for a recording.</summary>
    private string? LiveTag => Live ? Text.Live : null;
}
