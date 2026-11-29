namespace LouisAgent.Acp.Protocol;

/// <summary>
/// Reads Rider's lines so that the host's stop can end the wait for one. A read of stdin can't be cancelled once it
/// waits: .NET's <c>Console.In</c> reads synchronously, and checks its token only before it starts, on Windows and on
/// Linux alike. So the read runs off the server's thread, and only the wait for it is given the stop. A read the stop
/// leaves behind ends with the process, and a line it may still bring is never handed on, so no request runs twice or
/// after the stop.
/// </summary>
/// <remarks>
/// Louis's pick for FX281: a cancellable wait over a call that can't be cancelled, <c>Task.WaitAsync</c>, over a
/// pump that reads stdin into a channel and over waking the blocked read with each platform's own calls. It is the
/// smallest change, and it holds for any reader, stdin or a test's. What it costs: one pooled thread stays blocked on
/// the read until the process ends.
/// </remarks>
/// <param name="input">Stdin in Rider, or a test's reader.</param>
/// <seealso href="https://learn.microsoft.com/dotnet/api/system.threading.tasks.task.waitasync">Task.WaitAsync</seealso>
internal sealed class StoppableLineReader(TextReader input)
{
    /// <summary>The next line, or none once the line closes or the host is asked to stop.</summary>
    public async Task<string?> ReadLineAsync(CancellationToken stopping)
    {
        if (stopping.IsCancellationRequested) return null;

        // Off this thread: stdin's read blocks the thread that makes it, whatever token it is given.
        var read = Task.Run(input.ReadLine, CancellationToken.None);
        try
        {
            return await read.WaitAsync(stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            ObserveLeftBehind(read);
            return null;
        }
    }

    /// <summary>
    /// Keeps a read left behind from failing unseen: if stdin breaks after the stop, its failure is taken and dropped,
    /// since nothing is left to answer.
    /// </summary>
    private static void ObserveLeftBehind(Task read) =>
        read.ContinueWith(left => _ = left.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
}
