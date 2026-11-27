using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Forms;

/// <summary>The other ways on from a form, under its button: plain links in a row, spread across it.</summary>
public partial class FormLinks
{
    /// <summary>The links, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<FormLink> Links { get; set; } = [];
}
