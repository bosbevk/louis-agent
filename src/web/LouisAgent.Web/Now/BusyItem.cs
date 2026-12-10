using LouisAgent.Web.Now.Phases;

namespace LouisAgent.Web.Now;

/// <summary>
/// One open piece of the work in hand: its id, its headline, the last day it was worked on lately, how many of its
/// parts are in, and its phase in the plan. A piece with no work lately has no day, a piece with no counted parts
/// has none planned and none in, and a piece whose phase wasn't one we know has none.
/// </summary>
public sealed record BusyItem(
    string Id,
    string Headline,
    DateOnly? LastWorkedOn,
    int PartsIn,
    int PartsPlanned,
    WorkPhase? Phase,
    string? Detail = null);
