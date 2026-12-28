using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Text;

/// <summary>A quiet line of words, said softly beside what matters: an empty list, a loading, a note.</summary>
public partial class QuietLine
{
    private const string Hole = "{0}";

    private string Before => Text.Split(Hole, 2)[0];

    private string After => Text.Split(Hole, 2) is [_, var rest] ? rest : "";

    /// <summary>The words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>A part to set in bold where the words have a <c>{0}</c>, such as an email; none for none.</summary>
    [Parameter] public string? Bold { get; set; }

    /// <summary>The whole of the words, shown on a hover where the line is cut short; none for none.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>Layout classes from where it stands, such as its margins; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    private string Classes => Class is null ? "muted" : $"muted {Class}";
}
