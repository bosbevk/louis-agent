using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace LouisAgent.Web.Controls.Search;

/// <summary>
/// A search window over the page, such as for the chats or a site's places: a backdrop that closes it, the box with
/// its search icon and Esc, the results the page puts in it, and the keys that move among them at its foot. The box
/// hands back the query as it is typed and each key pressed; which keys it keeps from the browser is the page's.
/// </summary>
public partial class SearchDialog
{
    /// <summary>What the window is, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The box's id on the page.</summary>
    [Parameter, EditorRequired] public string InputId { get; set; } = "";

    /// <summary>What the empty box suggests.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>What is typed so far.</summary>
    [Parameter] public string Query { get; set; } = "";

    /// <summary>Told what is typed, on every keystroke.</summary>
    [Parameter] public EventCallback<string> QueryChanged { get; set; }

    /// <summary>Told each key pressed in the box.</summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    /// <summary>Whether the key just pressed is kept from the browser, such as an arrow the results take.</summary>
    [Parameter] public bool KeepKey { get; set; }

    /// <summary>Told when the backdrop is pressed.</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>The foot's words for moving among the results.</summary>
    [Parameter, EditorRequired] public string ChooseText { get; set; } = "";

    /// <summary>The foot's words for opening one.</summary>
    [Parameter, EditorRequired] public string OpenText { get; set; } = "";

    /// <summary>The results.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private ElementReference _input;

    /// <summary>Puts the cursor in the box, as the window opens.</summary>
    public ValueTask FocusAsync() => _input.FocusAsync();

    /// <summary>A keystroke: handed back as typed.</summary>
    private Task TypedAsync(ChangeEventArgs typed) => QueryChanged.InvokeAsync(typed.Value?.ToString() ?? "");
}
