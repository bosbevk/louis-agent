namespace LouisAgent.Web.Now;

/// <summary>
/// One open piece of work that had work lately: its id, its headline, the last day it was worked on, and how many of
/// its named parts are in. A piece with no named parts has none planned and none in.
/// </summary>
public sealed record BusyItem(string Id, string Headline, DateOnly LastWorkedOn, int PartsIn, int PartsPlanned);
