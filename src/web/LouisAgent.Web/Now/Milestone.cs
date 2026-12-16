namespace LouisAgent.Web.Now;

/// <summary>
/// One of the roadmap's milestones: its number, its name, and when it is expected, in the roadmap's own words
/// ("Around 2026-12-21"), since that is an estimate and not a date. It may also carry a short description of
/// what it is.
/// </summary>
public sealed record Milestone(int Number, string Name, string Expected, string? Detail = null);
