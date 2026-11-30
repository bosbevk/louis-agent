using System.Globalization;
using Jint.Runtime;

namespace LouisAgent.Web.Tests.Rules.Sites.FirstPaint;

/// <summary>
/// A clock held still for a script run in a test: every <c>new Date()</c> the script makes is this moment, on a
/// visitor's clock that reads UTC, so 20:00 in the test is 20:00 to the script on any machine.
/// </summary>
/// <remarks>
/// A Test Double, a stub, behind the engine's own time seam. It only answers "what time is it" and hands the rest,
/// reading a date's text and a zone's offset, to the engine's own time system, so dates behave as they always do.
/// </remarks>
internal sealed class HeldClock(DateTimeOffset now) : ITimeSystem
{
    /// <summary>What the engine does for everything except the moment it is.</summary>
    private readonly DefaultTimeSystem _engine = new(TimeZoneInfo.Utc, CultureInfo.InvariantCulture);

    /// <summary>The moment the clock is held at.</summary>
    public DateTimeOffset GetUtcNow() => now;

    /// <summary>The visitor's clock reads UTC, so a test's hour is the script's hour.</summary>
    public TimeZoneInfo DefaultTimeZone => TimeZoneInfo.Utc;

    /// <summary>Reads a date's text the way the engine always does.</summary>
    public bool TryParse(string date, out long epochMilliseconds) =>
        _engine.TryParse(date, out epochMilliseconds);

    /// <summary>The zone's offset for a moment, which is none, since the clock reads UTC.</summary>
    public TimeSpan GetUtcOffset(long epochMilliseconds) => _engine.GetUtcOffset(epochMilliseconds);
}
