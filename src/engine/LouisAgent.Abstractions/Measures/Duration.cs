using System.Globalization;

namespace LouisAgent.Abstractions.Measures;

/// <summary>
/// A length of time, written the way a person reads it: in the largest unit it fills whole, as "5 minutes", "1 hour"
/// or "20 seconds", so a limit is never said rounder than it is.
/// </summary>
/// <remarks>
/// A value type for the idea (Ask the type), beside <see cref="ByteSize"/>: a tool's description writes a wait the
/// same way wherever it states one, from here, rather than each dividing by a minute where it stands.
/// </remarks>
/// <param name="Span">The length of time.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record Duration(TimeSpan Span)
{
    /// <summary>The units a time is written in, largest first.</summary>
    private static readonly (string One, string Many, TimeSpan Size)[] Units =
    [
        ("day", "days", TimeSpan.FromDays(1)),
        ("hour", "hours", TimeSpan.FromHours(1)),
        ("minute", "minutes", TimeSpan.FromMinutes(1)),
        ("second", "seconds", TimeSpan.FromSeconds(1)),
        ("millisecond", "milliseconds", TimeSpan.FromMilliseconds(1))
    ];

    /// <summary>The time as the model and a person read it.</summary>
    public string Text
    {
        get
        {
            var (one, many, size) = Units.FirstOrDefault(unit => Span >= unit.Size && Span.Ticks % unit.Size.Ticks == 0,
                Units[^1]);
            long count = Span.Ticks / size.Ticks;
            return string.Create(CultureInfo.InvariantCulture, $"{count:#,0} {(count == 1 ? one : many)}");
        }
    }
}
