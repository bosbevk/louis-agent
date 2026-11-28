namespace LouisAgent.Web.Controls.Trails;

/// <summary>Where one step of a <see cref="Trail"/> stands: done, still waiting, or failed.</summary>
public enum TrailState
{
    /// <summary>The step came back.</summary>
    Done,

    /// <summary>The step is still running.</summary>
    Waiting,

    /// <summary>The step came back with a failure.</summary>
    Failed
}
