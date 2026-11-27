namespace LouisAgent.Web.Controls.Search;

/// <summary>What a <see cref="SearchLine"/> says: a group's heading, or that nothing was found.</summary>
public enum SearchLineKind
{
    /// <summary>A small heading over a group of results, such as Recent.</summary>
    Group,

    /// <summary>That nothing was found for what was typed.</summary>
    Nothing
}
