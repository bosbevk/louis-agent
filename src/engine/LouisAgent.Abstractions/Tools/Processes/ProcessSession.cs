using System.ComponentModel;
using System.Diagnostics;

namespace LouisAgent.Abstractions.Tools.Processes;

/// <summary>
/// The session a program on Linux or macOS was started in, which everything it starts stays in unless it asks for a
/// session of its own. It is what a job is on Windows.
/// </summary>
/// <seealso href="https://man7.org/linux/man-pages/man2/setsid.2.html">Linux: setsid</seealso>
internal static class ProcessSession
{
    /// <summary>How long the session is searched, in case its programs start others faster than they end.</summary>
    private static readonly TimeSpan SearchLimit = TimeSpan.FromSeconds(5);

    /// <summary>Ends every program in the session, and says whether none may still run.</summary>
    /// <param name="session">The session's id, which is the id of the program it was made for.</param>
    public static bool TryEnd(int session)
    {
        var watch = Stopwatch.StartNew();
        var found = new HashSet<int>();
        bool allEnded = true;

        // Searched until nothing new is in it, since a program may start another just before it ends. Never until it is
        // empty: an ended program stays listed for as long as nobody collects its exit code.
        while (watch.Elapsed < SearchLimit)
        {
            int before = found.Count;
            foreach (Process process in Process.GetProcesses())
                using (process)
                    if (IsIn(process, session) && found.Add(process.Id))
                        allEnded &= TryEnd(process);

            if (found.Count == before) return allEnded;
        }

        return false;
    }

    /// <summary>Whether the process is in the session; one that ended meanwhile is in none.</summary>
    private static bool IsIn(Process process, int session)
    {
        try
        {
            return process.SessionId == session;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Ends one process, and says whether the system let it; one that ended meanwhile is no refusal.</summary>
    private static bool TryEnd(Process process)
    {
        try
        {
            process.Kill();
            return true;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}
