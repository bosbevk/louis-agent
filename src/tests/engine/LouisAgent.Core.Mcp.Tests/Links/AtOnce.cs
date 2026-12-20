namespace LouisAgent.Core.Mcp.Tests.Links;

/// <summary>
/// Runs two things on two threads that wait for each other and then start together, so a race between them has its
/// best chance to show.
/// </summary>
internal static class AtOnce
{
    /// <summary>How many threads wait for each other before they start.</summary>
    private const int Threads = 2;

    /// <summary>What the two gave back, the first's first, once both are done.</summary>
    public static async Task<T[]> RunAsync<T>(Func<T> first, Func<T> second)
    {
        using var start = new Barrier(Threads);
        return await Task.WhenAll(StartWithTheOther(start, first), StartWithTheOther(start, second));
    }

    /// <summary>Starts this on a thread of its own, to run once the other thread is ready too.</summary>
    private static Task<T> StartWithTheOther<T>(Barrier start, Func<T> work) =>
        Task.Run(() =>
        {
            start.SignalAndWait();
            return work();
        });
}
