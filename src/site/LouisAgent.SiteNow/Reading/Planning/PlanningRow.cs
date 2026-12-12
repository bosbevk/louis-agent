namespace LouisAgent.SiteNow.Reading.Planning;

/// <summary>One published row. Private plans and issue bodies never enter the site feed.</summary>
internal sealed record PlanningRow(
    string Id,
    string Name,
    string Status,
    string Kind,
    DateOnly? Completed = null,
    string? Phase = null,
    int Children = 0,
    string? Detail = null,
    int? Number = null,
    string? Expected = null,
    string? References = null);
