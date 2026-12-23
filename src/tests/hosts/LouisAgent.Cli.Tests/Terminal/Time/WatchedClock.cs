using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Terminal.Time;

/// <summary>
/// A clock a test moves, which knows how many of its timers are still there. As with the computer's own, whoever lets a
/// timer go can wait for what it was doing just then.
/// </summary>
/// <remarks>
/// Decorator over .NET's fake clock, whose timers don't wait for anything when they are let go, so on it alone a row
/// drawn too late could never be seen.
/// </remarks>
internal sealed class WatchedClock : FakeTimeProvider
{
    /// <summary>How many timers were made.</summary>
    private int _made;

    /// <summary>How many of them were let go.</summary>
    private int _gone;

    /// <summary>How many timers were made.</summary>
    public int Made => Volatile.Read(ref _made);

    /// <summary>How many timers are still there.</summary>
    public int Left => Made - Volatile.Read(ref _gone);

    /// <summary>The timer that was set or went off last is to go off again.</summary>
    public bool IsSet { get; private set; }

    /// <summary>Happens when a timer goes off, before it does anything, on the thread it goes off on.</summary>
    public Action GoingOff { get; set; } = () => { };

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Interlocked.Increment(ref _made);
        var watched = new WatchedTimer(this, callback);
        watched.Timer = base.CreateTimer(watched.GoOff, state, dueTime, period);
        return watched;
    }

    /// <summary>One timer of this clock's.</summary>
    private sealed class WatchedTimer(WatchedClock clock, TimerCallback callback) : ITimer
    {
        /// <summary>Whether it was let go already; one when it was.</summary>
        private int _isGone;

        /// <summary>It goes off again by itself.</summary>
        private bool _repeats;

        /// <summary>Ends with what it does now.</summary>
        private volatile Task _going = Task.CompletedTask;

        /// <summary>What times it.</summary>
        public ITimer Timer { get; set; } = null!;

        /// <summary>Does what it was made for.</summary>
        public void GoOff(object? state)
        {
            var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _going = ended.Task;
            clock.IsSet = _repeats;
            try
            {
                clock.GoingOff();
                callback(state);
            }
            finally
            {
                ended.SetResult();
            }
        }

        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            _repeats = period != Timeout.InfiniteTimeSpan;
            clock.IsSet = dueTime != Timeout.InfiniteTimeSpan;
            return Timer.Change(dueTime, period);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isGone, 1) == 0) Interlocked.Increment(ref clock._gone);
            Timer.Dispose();
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            Dispose();
            return new ValueTask(_going);
        }
    }
}
