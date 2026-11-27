using LouisAgent.Web.Controls.Trails;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Cards;

/// <summary>
/// A piece of work on a card, such as a task a chat handed to a subagent: who does it, under a small label and beside
/// their picture, where it stands in a pill, the card's edge alive while the work runs, and under that head what the
/// page puts there.
/// </summary>
public partial class WorkCard
{
    /// <summary>The small label over who does it, such as "Handed to".</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>Who does the work.</summary>
    [Parameter, EditorRequired] public string Who { get; set; } = "";

    /// <summary>Their picture's address; none draws none.</summary>
    [Parameter] public string? Picture { get; set; }

    /// <summary>Where the work stands.</summary>
    [Parameter] public TrailState State { get; set; }

    /// <summary>Where it stands, in words, in the pill.</summary>
    [Parameter, EditorRequired] public string StateText { get; set; } = "";

    /// <summary>What the card holds under its head.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The card's classes: a work card, alive while it runs, marked when it failed.</summary>
    private string Classes => State switch
    {
        TrailState.Waiting => "work-item running",
        TrailState.Failed => "work-item failed",
        _ => "work-item"
    };
}
