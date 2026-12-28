using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Labels;

/// <summary>A closable line that tells the person something.</summary>
public partial class Notice
{
    private readonly string _wordsId = $"notice-{Guid.NewGuid():N}";
    private ElementReference _line;

    [Parameter] public string? Text { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>What its closing button is called.</summary>
    [Parameter] public string CloseLabel { get; set; } = "Close";

    /// <summary>Layout classes from where it stands, such as its margins; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Gives it the focus, once it is drawn.</summary>
    public ValueTask FocusAsync() => _line.FocusAsync();
}
