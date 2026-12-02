using LouisAgent.Choices;
using System.ComponentModel;
using LouisAgent.Core.Sessions;
using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Agent.EngineTools.Clock.Messages;
using LouisAgent.Core.Agent.EngineTools.Clock.Messages.Holes;

namespace LouisAgent.Core.Agent.EngineTools.Clock;

/// <summary>
/// Today's date and the time: a model doesn't know what day it is, so "this week", "recent" or "how long ago" would
/// be guesses. Registered for every session by the engine, since a chat's sessions may load no toolset that has it.
/// In the user's time zone when they shared it (<see cref="UserPlace"/>), else the host's (<c>Agent:HostTimeZone</c>;
/// core names no country), else the machine's own. It names the part of the day too, so a greeting follows the clock.
/// </summary>
public sealed class ClockTools(TimeProvider? time = null, string? hostTimeZone = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    // A setting that names no zone this machine knows falls back to the machine's own, not to a crash at start-up.
    private readonly TimeZoneInfo _host = UserPlace.FindTimeZone(hostTimeZone) ?? TimeZoneInfo.Local;

    /// <summary>Today and the time now where the user is, with the week and the part of the day.</summary>
    [Description(
        "Today's date and the time now where the user is (the host's time zone unless they shared another), with " +
        "the weekday, the week number and the part of the day. Use it for anything relative to today: 'this week', " +
        "'recent', 'how long ago', a deadline, a greeting.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetToday()
    {
        TimeZoneInfo zone = UserPlace.FindTimeZone(UserPlace.Current?.TimeZone) ?? _host;
        DateTimeOffset now = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone);
        var invariant = CultureInfo.InvariantCulture;
        var today = new TodayHoles(now.ToString("dddd", invariant), now.ToString("d MMMM yyyy", invariant),
            now.ToString("HH:mm", invariant), zone.Id, now.ToString("zzz", invariant),
            now.ToString("yyyy-MM-dd'T'HH:mm:sszzz", invariant), ISOWeek.GetWeekOfYear(now.DateTime),
            PartOf(now.Hour).Wire());
        return MessageText.Format(ClockToolMessage.Today, today);
    }

    /// <summary>
    /// The part of the day an hour falls in, said for the model so it never judges 01:40 itself.
    /// </summary>
    /// <remarks>Guard arms from the night's end, read like the table in <see cref="PartOfDay"/>.</remarks>
    private static PartOfDay PartOf(int hour) => hour switch
    {
        < 5 => PartOfDay.Night,
        < 12 => PartOfDay.Morning,
        < 18 => PartOfDay.Afternoon,
        < 22 => PartOfDay.Evening,
        _ => PartOfDay.Night,
    };
}
