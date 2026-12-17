using System.Diagnostics;
using System.Runtime.InteropServices;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Tools.Processes.Messages;
using LouisAgent.Abstractions.Tools.Processes.Messages.Holes;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

namespace LouisAgent.Abstractions.Tools.Processes;

/// <summary>
/// A running program with everything it started, waited for until it ends, its time is up or its caller stops it. One
/// that ends by itself leaves alone what it detached, such as a build server.
/// </summary>
/// <seealso href="https://learn.microsoft.com/windows/win32/procthread/job-objects">Microsoft: job objects</seealso>
internal sealed class ProcessTree : IDisposable
{
    /// <summary>How long a stopped program's last output is waited for, in case something still holds it.</summary>
    private static readonly TimeSpan LastOutputWait = TimeSpan.FromSeconds(5);

    /// <summary>The exit code Windows gives what a stop ended.</summary>
    private const uint StoppedExitCode = 1;

    private static readonly ILogger Log = PackLog.For<ProcessTree>();

    private readonly Process _process;
    private readonly SafeWaitHandle? _job;

    private ProcessTree(Process process, SafeWaitHandle? job) => (_process, _job) = (process, job);

    /// <summary>Starts the program its caller described, ready to be stopped with all it starts.</summary>
    public static ProcessTree Start(Process process)
    {
        // Off Windows, where the same setting means something else, the program starts in a session of its own, so
        // all it starts can be found by it. It has no terminal there to ask anyone anything on.
        process.StartInfo.StartDetached = !OperatingSystem.IsWindows();
        process.Start();

        // Right after the start: what the program starts from here on is in the job. What it started before is found by
        // its parent when the tree is stopped.
        return new ProcessTree(process, OperatingSystem.IsWindows() ? JobAround(process) : null);
    }

    /// <summary>
    /// Waits for the program's end and all its output, and says how that came out. Past the limit, or once the token is
    /// cancelled, the whole tree is stopped first.
    /// </summary>
    public TreeEnd WaitOrStop(TimeSpan limit, CancellationToken cancellationToken)
    {
        // Ends once the program has ended and both its outputs are closed, which a program it left may still hold open.
        Task ended = _process.WaitForExitAsync(CancellationToken.None);
        try
        {
            if (ended.Wait(limit, cancellationToken)) return TreeEnd.Ended;
        }
        catch (OperationCanceledException)
        {
            // Stopped by its caller, so it is stopped below like one past its time.
        }

        // An output still open after the stop is held by a program the stop didn't find. One the system refused to end
        // may hold it for as long as it runs, so there is nothing to wait for.
        return DescribeStop(TryStop() && ended.Wait(LastOutputWait, CancellationToken.None));
    }

    /// <summary>
    /// The same wait for a caller that reads the program's outputs itself and holds no thread meanwhile.
    /// </summary>
    /// <param name="outputs">Ends once the caller has read both outputs to their end.</param>
    /// <param name="limit">How long the program may run.</param>
    /// <param name="cancellationToken">Stops the program.</param>
    public async Task<TreeEnd> WaitOrStopAsync(Task outputs, TimeSpan limit, CancellationToken cancellationToken)
    {
        // Nobody but the caller knows when the outputs are closed here, so the program's end alone isn't enough.
        Task ended = Task.WhenAll(_process.WaitForExitAsync(CancellationToken.None), outputs);
        if (await EndsWithinAsync(ended, limit, cancellationToken).ConfigureAwait(false))
        {
            // An output that couldn't be read is the caller's to hear of.
            await ended.ConfigureAwait(false);
            return TreeEnd.Ended;
        }

        return DescribeStop(TryStop() &&
                            await EndsWithinAsync(ended, LastOutputWait, CancellationToken.None).ConfigureAwait(false));
    }

    /// <summary>Whether the task ended before the limit passed or the token was cancelled.</summary>
    private static async Task<bool> EndsWithinAsync(Task task, TimeSpan limit, CancellationToken cancellationToken)
    {
        await task.WaitAsync(limit, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return task.IsCompleted;
    }

    /// <summary>
    /// How a stop came out. One that may have left something running is logged, for whoever keeps the machine.
    /// </summary>
    private TreeEnd DescribeStop(bool isStopped)
    {
        if (isStopped) return TreeEnd.Stopped;

        var program = new ProgramMayStillRunHoles(Path.GetFileName(_process.StartInfo.FileName), _process.Id);
        Log.Log(LogLevel.Warning, ProcessLogMessage.ProgramMayStillRun, program);
        return TreeEnd.MayStillRun;
    }

    /// <summary>Lets the job go, which ends nothing that is in it.</summary>
    public void Dispose() => _job?.Dispose();

    /// <summary>
    /// Ends the program and everything it started that can still be found, and says whether the system let it.
    /// </summary>
    private bool TryStop()
    {
        // Finds each program by a parent that still runs, one in a session of its own too.
        bool ended = true;
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (AggregateException)
        {
            ended = false;
        }

        // Then what lost its parent, as Git Bash's programs do when they start: only the job or the session still knows
        // it. The job ends what the kill was refused too.
        return OperatingSystem.IsWindows() ? TryEndJob() || ended : ProcessSession.TryEnd(_process.Id) && ended;
    }

    /// <summary>Ends every program in the job, and says whether there was one and Windows ended it.</summary>
    private bool TryEndJob() => _job is not null && TerminateJobObject(_job, StoppedExitCode);

    /// <summary>
    /// A Windows job holding the process, or none when Windows makes none or won't put the process in it.
    /// </summary>
    private static SafeWaitHandle? JobAround(Process process)
    {
        // It has no limits set: ending with its handle would take a detached build server along, and allowing a
        // breakaway would let Git Bash's programs leave it.
        SafeWaitHandle job = CreateJobObject(0, null);
        if (!job.IsInvalid && AssignProcessToJobObject(job, process.SafeHandle)) return job;
        job.Dispose();
        return null;
    }

    /// <summary>Makes a job, a group of processes Windows can end together.</summary>
    [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeWaitHandle CreateJobObject(nint security, string? name);

    /// <summary>Puts a process in the job, and with it every process it starts from then on.</summary>
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(SafeWaitHandle job, SafeProcessHandle process);

    /// <summary>Ends every process in the job.</summary>
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateJobObject(SafeWaitHandle job, uint exitCode);
}
