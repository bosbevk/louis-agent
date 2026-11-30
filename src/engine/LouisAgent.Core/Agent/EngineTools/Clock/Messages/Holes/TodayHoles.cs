namespace LouisAgent.Core.Agent.EngineTools.Clock.Messages.Holes;

/// <summary>
/// Today where the user is: the weekday, the date, the time, the zone and its offset, the same moment in ISO, the
/// week number and the part of the day.
/// </summary>
public sealed record TodayHoles(
    string Weekday,
    string Date,
    string Time,
    string Zone,
    string Offset,
    string Iso,
    int Week,
    string Part);
