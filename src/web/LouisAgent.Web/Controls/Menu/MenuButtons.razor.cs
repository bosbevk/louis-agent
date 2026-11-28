using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Menu;

/// <summary>
/// A row of a site's pages as buttons, such as a mocked website's menu, where a press goes to a page within the page
/// rather than a link to another address: the open one marked, for a screen reader too. A site's own class gives the
/// row a look of its own.
/// </summary>
public partial class MenuButtons
{
    /// <summary>The pages, in their order.</summary>
    [Parameter, EditorRequired] public IEnumerable<PageEntry> Pages { get; set; } = [];

    /// <summary>The path of the page open now; none marks none.</summary>
    [Parameter] public string? Current { get; set; }

    /// <summary>Told the path of the page pressed.</summary>
    [Parameter] public EventCallback<string> OnGo { get; set; }

    /// <summary>A site's own class for the row, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>A page's class when it is the one open.</summary>
    private string? CurrentClass(PageEntry page) => page.Path == Current ? "is-current" : null;

    /// <summary>A page's mark for a screen reader when it is the one open; none for the others.</summary>
    private string? CurrentMark(PageEntry page) => page.Path == Current ? "page" : null;
}
