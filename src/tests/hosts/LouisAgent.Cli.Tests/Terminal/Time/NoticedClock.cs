using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Terminal.Time;

/// <summary>A clock a test moves, which says so when something starts to wait on it.</summary>
/// <param name="waitStarted">Happens once a wait is timed, before the one who waits goes on.</param>
internal sealed class NoticedClock(Action waitStarted) : FakeTimeProvider
{
    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        waitStarted();
        return timer;
    }
}
