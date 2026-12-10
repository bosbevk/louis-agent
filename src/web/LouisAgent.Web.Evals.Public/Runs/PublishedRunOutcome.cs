namespace LouisAgent.Web.Evals.Public.Runs;

/// <summary>What reading the site's published run came to.</summary>
public enum PublishedRunOutcome
{
    /// <summary>The run was read, and its note when there is one.</summary>
    Found,

    /// <summary>The site publishes no run.</summary>
    NonePublished,

    /// <summary>A run is there, but it couldn't be fetched or isn't a run.</summary>
    Unreadable
}
