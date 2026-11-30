using Microsoft.Extensions.Internal;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// The memory cache's clock, read from the test's fake time, so an entry runs out when the test moves the time and
/// not when the machine's clock does.
/// </summary>
/// <remarks>
/// Adapter: the memory cache asks an <see cref="ISystemClock"/> for the time, while the cache and the test hold a
/// <see cref="TimeProvider"/>; this hands the one to the other, so both read the same moment.
/// </remarks>
internal sealed class CacheClock(TimeProvider time) : ISystemClock
{
    /// <summary>The fake time's now.</summary>
    public DateTimeOffset UtcNow => time.GetUtcNow();
}
