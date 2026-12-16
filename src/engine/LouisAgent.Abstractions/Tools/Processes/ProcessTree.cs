using System.Diagnostics;
using System.Runtime.InteropServices;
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

    private readonly Process _process;
    private readonly SafeWaitHandle? _job;

    private ProcessTree(Process process, SafeWaitHandle? job) => (_process, _job) = (process, job);

    /// <summary>Starts the program its caller described, ready to be stopped with all it starts.</summary>
    public static ProcessTree Start(Process process)
    {
        process.Start();
        // Right after the start: what the program starts from here on is in the job. What it started before is found by
        // its parent when the tree is stopped.
        return new ProcessTree(process, OperatingSystem.IsWindows() ? JobAround(process) : null);
    }

    /// <summary>
    /// Waits for the program's end and all its output, and says whether they came in time. Past the limit, or once the
    /// token is cancelled, the whole tree is stopped first.
    /// </summary>
    public bool WaitOrStop(TimeSpan limit, CancellationToken cancellationToken)
    {
        // Ends once the program has ended and both its outputs are closed, which a program it left may still hold open.
        Task ended = _process.WaitForExitAsync(CancellationToken.None);
        try
        {
            if (ended.Wait(limit, cancellationToken)) return true;
        }
        catch (OperationCanceledException)
        {
            // Stopped by its caller, so it is stopped below like one past its time.
        }

        Stop();
        ended.Wait(LastOutputWait, CancellationToken.None);
        return false;
    }

    /// <summary>Lets the job go, which ends nothing that is in it.</summary>
    public void Dispose() => _job?.Dispose();

    /// <summary>Ends the program and everything it started that can still be found.</summary>
    private void Stop()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (AggregateException)
        {
            // One of them couldn't be ended this way; the job, where there is one, still ends it.
        }

        // Git Bash's programs lose their parent as they start, so only the job still knows them.
        if (_job is not null) TerminateJobObject(_job, StoppedExitCode);
    }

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
