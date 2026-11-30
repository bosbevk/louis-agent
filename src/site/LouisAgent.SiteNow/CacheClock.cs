using Microsoft.Extensions.Internal;

namespace LouisAgent.SiteNow;

/// <summary>
/// The memory cache's clock, read from the time the /now cache is given, so an entry runs out by that time and not
/// by a clock of the memory cache's own.
/// </summary>
/// <remarks>
/// Adapter: the memory cache asks an <see cref="ISystemClock"/> for the time, while the /now cache holds a
/// <see cref="TimeProvider"/>; this hands the one to the other, so both read the same moment, in a host and in a test
/// that moves a fake time.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/adapter">Adapter (Refactoring.Guru)</seealso>
internal sealed class CacheClock(TimeProvider time) : ISystemClock
{
    /// <summary>The time's now.</summary>
    public DateTimeOffset UtcNow => time.GetUtcNow();
}
