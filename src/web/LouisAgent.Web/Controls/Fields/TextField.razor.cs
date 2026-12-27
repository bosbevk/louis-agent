using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// One labelled box of a form a person fills in (F142): a line, or a box of several lines. It hands back what is
/// typed as it is typed, so a preview beside the form keeps up, and nothing at all for a box left empty, so a field
/// that may be left out stays out.
/// </summary>
public partial class TextField
{
    private ElementReference _box;

    /// <summary>What the box is for, shown over it.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>What it holds; nothing for an empty box.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>
    /// Told what the box holds now: on every keystroke, and once more, tidied, when the person leaves it.
    /// </summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Whether the box holds several lines.</summary>
    [Parameter]
    public bool Multiline { get; set; }

    /// <summary>How many lines a box of several shows before it scrolls.</summary>
    [Parameter]
    public int Rows { get; set; } = 3;

    /// <summary>A line of help under the box.</summary>
    [Parameter]
    public string? Hint { get; set; }

    /// <summary>What an empty box suggests.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>What the box holds, which says how the browser treats it; plain text when not given.</summary>
    [Parameter]
    public TextKind Kind { get; set; } = TextKind.Text;

    /// <summary>Told once the person leaves the box, with what it holds, for a page that keeps it only then.</summary>
    [Parameter]
    public EventCallback<string?> OnLeft { get; set; }

    /// <summary>Whether the box can only be read, such as a value the server keeps.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Whether the form can't be sent with the box empty.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>The most letters the box takes; no limit for none.</summary>
    [Parameter]
    public int? MaxLength { get; set; }

    /// <summary>Why what the box holds was refused, under it; none for none.</summary>
    [Parameter]
    public string? Error { get; set; }

    /// <summary>The box's type for its kind.</summary>
    /// <remarks>A switch expression on the kind, one arm a case (ADR 0051).</remarks>
    private string InputType => Kind switch
    {
        TextKind.Email => "email",
        TextKind.Password => "password",
        TextKind.Search => "search",
        TextKind.Number => "number",
        TextKind.Url => "url",
        _ => "text"
    };

    /// <summary>What the browser may fill the box with, for its kind.</summary>
    private string AutoComplete => Kind switch
    {
        TextKind.Email => "email",
        TextKind.Password => "current-password",
        TextKind.OneTimeCode => "one-time-code",
        _ => "off"
    };

    /// <summary>The keyboard a phone shows for its kind; none for a plain one.</summary>
    private string? InputMode => Kind switch
    {
        TextKind.Email => "email",
        TextKind.Number => "decimal",
        TextKind.Url => "url",
        _ => null
    };

    /// <summary>Puts the cursor in the box, for a page that opens to be typed into.</summary>
    public ValueTask FocusAsync() => _box.FocusAsync();

    /// <summary>
    /// A keystroke: handed back as typed. Tidying it here would take away the space just typed between two words.
    /// </summary>
    private Task TypedAsync(ChangeEventArgs typed)
    {
        string text = typed.Value?.ToString() ?? "";
        return ValueChanged.InvokeAsync(string.IsNullOrWhiteSpace(text) ? null : text);
    }

    /// <summary>The person left the box: the spaces around what they typed go.</summary>
    private async Task LeftAsync(ChangeEventArgs left)
    {
        string text = (left.Value?.ToString() ?? "").Trim();
        string? held = text.Length == 0 ? null : text;
        await ValueChanged.InvokeAsync(held);
        await OnLeft.InvokeAsync(held);
    }
}
