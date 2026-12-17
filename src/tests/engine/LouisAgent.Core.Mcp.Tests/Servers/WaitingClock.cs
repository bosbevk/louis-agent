using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Mcp.Tests.Servers;

/// <summary>
/// A clock a test moves, which also says when something has begun to wait on it, so a test never moves it before
/// there is anything to wake.
/// </summary>
internal sealed class WaitingClock() : FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 8, 30, 59, TimeSpan.Zero))
{
    private readonly ConcurrentDictionary<TimeSpan, SemaphoreSlim> _begun = new();

    /// <summary>Makes the timer, and then says that a wait of its length has begun.</summary>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ITimer timer = base.CreateTimer(callback, state, dueTime, period);
        BegunFor(dueTime).Release();
        return timer;
    }

    /// <summary>
    /// Ends when a wait of exactly this length has begun that no earlier call here was told of; a test that waits too
    /// long for it fails.
    /// </summary>
    public async Task SeeAWaitOfAsync(TimeSpan length) =>
        Assert.That(await BegunFor(length).WaitAsync(HeldRequests.Patience), Is.True, $"no wait of {length} began");

    /// <summary>The waits of this length that began and were not asked for yet.</summary>
    private SemaphoreSlim BegunFor(TimeSpan length) => _begun.GetOrAdd(length, _ => new SemaphoreSlim(0));
}
