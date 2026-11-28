using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Trails;

/// <summary>
/// One step of a <see cref="Trail"/>: its sign for where it stands, its name and what it was given; a step that handed
/// work on holds, under that line, what the page puts there, such as who took it and their own trail.
/// </summary>
public partial class TrailStep
{
    /// <summary>Where the step stands.</summary>
    [Parameter] public TrailState State { get; set; }

    /// <summary>The step's name, such as the tool it called.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>What the step was given, in short.</summary>
    [Parameter] public string? Detail { get; set; }

    /// <summary>What a step that handed its work on holds under its name line.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The step's classes: a step, and where it stands.</summary>
    private string Classes => $"trail-step {StateClass}{(ChildContent is null ? "" : " has-body")}";

    /// <summary>Where the step stands, as its class.</summary>
    private string StateClass => State switch
    {
        TrailState.Waiting => "is-waiting",
        TrailState.Failed => "is-failed",
        _ => "is-done"
    };
}
