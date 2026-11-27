namespace LouisAgent.Web.Controls.Trails;

/// <summary>
/// The sign beside a step for its state: dots while it waits, a cross when it failed, a tick when it's done.
/// </summary>
/// <remarks>
/// A switch on the state, one arm a case, so the three signs live in one place for every part that marks a step.
/// </remarks>
public static class TrailMarks
{
    /// <summary>The state's sign.</summary>
    public static string Of(TrailState state) => state switch
    {
        TrailState.Waiting => "⋯",
        TrailState.Failed => "✗",
        _ => "✓"
    };
}
