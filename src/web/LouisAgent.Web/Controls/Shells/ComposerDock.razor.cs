using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Shells;

/// <summary>Where the message box sits: at the main column's foot, or in its middle while the chat is empty.</summary>
public partial class ComposerDock
{
    /// <summary>Whether it sits in the middle of an empty chat.</summary>
    [Parameter] public bool Centred { get; set; }

    /// <summary>The message box.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
