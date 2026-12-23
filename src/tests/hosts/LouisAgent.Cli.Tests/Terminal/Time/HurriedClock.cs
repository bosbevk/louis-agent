namespace LouisAgent.Cli.Tests.Terminal.Time;

/// <summary>A clock on which every wait is over at once, for a test in which nothing comes while it waits.</summary>
internal sealed class HurriedClock : TimeProvider
{
    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        System.CreateTimer(callback, state, TimeSpan.Zero, period);
}
