using System.Diagnostics;
using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Processes;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Abstractions.Tools.Processes;

namespace LouisAgent.Abstractions.Tools;

/// <summary>
/// Runs a program without a shell, its arguments passed as they are, and brings back what it printed. Every tool and
/// skill that starts a process goes through it.
/// </summary>
public static class ProcessRunner
{
    /// <summary>
    /// How much of its output the answer about a program that may still run quotes, so that a tool which keeps only the
    /// end of an answer keeps its first words too.
    /// </summary>
    private const int NotStoppedTail = 2000;

    /// <summary>
    /// How a run ended: its exit code, everything it printed, and whether it ran out of time and was killed.
    /// </summary>
    public sealed record Result(int ExitCode, string Output, bool TimedOut)
    {
        /// <summary>
        /// What it printed on its error stream, or why the runner couldn't run or stop it, when the two outputs are
        /// read apart; otherwise empty, and <see cref="Output"/> holds everything.
        /// </summary>
        public string Error { get; init; } = "";

        /// <summary>It was to be stopped, but it or a program it started may still be running.</summary>
        public bool MayStillRun { get; init; }
    }

    /// <summary>Splits a command-line string on spaces, honouring double quotes.</summary>
    public static List<string> SplitArguments(string arguments)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(arguments)) return result;

        var current = new StringBuilder();
        bool inQuotes = false;
        foreach (char c in arguments)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0) result.Add(current.ToString());
        return result;
    }

    /// <summary>
    /// The start of a program as its account's user, without the host's secrets and with what its caller hands it,
    /// for a caller that must read the program's two outputs apart.
    /// </summary>
    public static ProcessStartInfo CreateStartInfo(
        string fileName,
        IEnumerable<string> args,
        string workingDirectory,
        ChildAccount account,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        if (account.RunAs is { } user) psi.UserName = user;

        // The child starts from the host's environment less what it must never see, then gets its caller's own.
        ChildEnvironment.Clean(psi.Environment);
        // Another user writes under their own home, as su - would give it, never under the host's.
        if (account.Home is { } home) psi.Environment["HOME"] = home;
        if (environment is not null)
            foreach (var (key, value) in environment)
                psi.Environment[key] = value;
        return psi;
    }

    /// <summary>
    /// Runs a program with these arguments, as its account's user and without the host's secrets, and brings back
    /// its exit code and output. A run past its time, or stopped by its caller, is killed with every process it started
    /// that can still be found, and the output says so when one past its time may still run.
    /// </summary>
    /// <param name="fileName">The program.</param>
    /// <param name="args">Its arguments, each passed as it is.</param>
    /// <param name="workingDirectory">Where it runs.</param>
    /// <param name="timeout">How long it may run.</param>
    /// <param name="account">The user it runs as.</param>
    /// <param name="standardInput">What it reads on its input; none closes the input at once.</param>
    /// <param name="environment">Variables its caller hands it on purpose, set once the secrets are out.</param>
    /// <param name="cancellationToken">Stops the run; one already cancelled starts nothing.</param>
    /// <exception cref="OperationCanceledException">The run was stopped through its token.</exception>
    public static Result Run(
        string fileName,
        IEnumerable<string> args,
        string workingDirectory,
        TimeSpan timeout,
        ChildAccount account,
        string? standardInput = null,
        IReadOnlyDictionary<string, string>? environment = null,
        CancellationToken cancellationToken = default) =>
        Run(fileName, args, workingDirectory, timeout, account, standardInput, environment, true, cancellationToken);

    /// <summary>Runs a program for a machine-readable stdout result, draining stderr separately.</summary>
    public static Result RunStandardOutput(string fileName, IEnumerable<string> args, string workingDirectory,
        TimeSpan timeout, ChildAccount account, IReadOnlyDictionary<string, string>? environment = null) =>
        Run(fileName, args, workingDirectory, timeout, account, null, environment, false, CancellationToken.None);

    /// <summary>
    /// Runs the program as its caller described it, and brings back its two outputs apart and exactly as written. It is
    /// stopped as <see cref="Run"/> stops one, and is awaited, so a web request holds no thread while it runs.
    /// </summary>
    /// <param name="start">The program's start, as <see cref="CreateStartInfo"/> makes it.</param>
    /// <param name="timeout">How long it may run.</param>
    /// <param name="cancellationToken">Stops the run; one already cancelled starts nothing.</param>
    /// <exception cref="OperationCanceledException">The run was stopped through its token.</exception>
    public static async Task<Result> RunApartAsync(ProcessStartInfo start, TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var process = new Process { StartInfo = start };
            using ProcessTree tree = ProcessTree.Start(process);
            // The program gets no input: one that asks for some finds it already ended.
            if (start.RedirectStandardInput) process.StandardInput.Close();
            using var output = new OutputRead(process.StandardOutput);
            using var error = new OutputRead(process.StandardError);

            TreeEnd end = await tree
                .WaitOrStopAsync(Task.WhenAll(output.Ended, error.Ended), timeout, cancellationToken)
                .ConfigureAwait(false);
            ReportCutOff(end, cancellationToken);
            return end switch
            {
                TreeEnd.Ended => new Result(process.ExitCode, output.Text, TimedOut: false) { Error = error.Text },
                TreeEnd.Stopped => new Result(-1, output.Text, TimedOut: true) { Error = error.Text },
                _ => new Result(-1, "", TimedOut: false)
                {
                    // The error quotes the program's own error output.
                    Error = SayNotStopped(start.FileName, error.Text),
                    MayStillRun = true
                }
            };
        }
        // A stop by the caller is the caller's, and always comes through.
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new Result(-1, "", TimedOut: false) { Error = SayNotRun(start.FileName, ex) };
        }
    }

    /// <summary>Runs a child with or without its diagnostic stream in the returned output.</summary>
    private static Result Run(string fileName, IEnumerable<string> args, string workingDirectory, TimeSpan timeout,
        ChildAccount account, string? standardInput, IReadOnlyDictionary<string, string>? environment,
        bool includeStandardError, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var psi = CreateStartInfo(fileName, args, workingDirectory, account, environment);
            psi.RedirectStandardInput = true;

            using var process = new Process { StartInfo = psi };
            var output = new StringBuilder();
            object gate = new();
            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data is not null)
                    lock (gate)
                        output.AppendLine(e.Data);
            };
            process.ErrorDataReceived += (_, e) =>
            {
                if (includeStandardError && e.Data is not null)
                    lock (gate)
                        output.AppendLine(e.Data);
            };

            using ProcessTree tree = ProcessTree.Start(process);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            // Not waited for: a child that never reads its input would hold the write past the limit.
            _ = WriteInputAsync(process.StandardInput, standardInput);

            TreeEnd end = tree.WaitOrStop(timeout, cancellationToken);
            ReportCutOff(end, cancellationToken);
            string printed;
            lock (gate) printed = output.ToString();
            return end switch
            {
                TreeEnd.Ended => new Result(process.ExitCode, printed, TimedOut: false),
                TreeEnd.Stopped => new Result(-1, printed, TimedOut: true),
                // Not marked as timed out, since every tool tells the model that such a run was killed.
                _ => new Result(-1, SayNotStopped(fileName, printed), TimedOut: false) { MayStillRun = true }
            };
        }
        // A stop by the caller is the caller's, and always comes through.
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new Result(-1, SayNotRun(fileName, ex), TimedOut: false);
        }
    }

    /// <summary>
    /// Accounts for a run that didn't end by itself: the caller's stop is thrown, a time limit reported.
    /// </summary>
    private static void ReportCutOff(TreeEnd end, CancellationToken cancellationToken)
    {
        if (end == TreeEnd.Ended) return;

        cancellationToken.ThrowIfCancellationRequested();
        // Cut off at its limit: its tool answers with what it printed, and nobody knows how far it got.
        EffectOutcome.ReportUnknown();
    }

    /// <summary>What is said of a program past its time that couldn't be stopped whole.</summary>
    private static string SayNotStopped(string program, string printed)
    {
        var notStopped = new ProgramNotStoppedHoles(program, Tail(printed, NotStoppedTail));
        return MessageText.Format(ToolMessage.ProgramNotStopped, notStopped);
    }

    /// <summary>What is said of a program that couldn't be run.</summary>
    private static string SayNotRun(string program, Exception why)
    {
        var failed = new ProcessStartFailedHoles(program, why.Message);
        return MessageText.Format(ToolMessage.ProcessStartFailed, failed);
    }

    /// <summary>
    /// Hands the child its input and closes the pipe. A child that exits before it reads the input closes its end
    /// first, and the write then throws "Broken pipe", which only means the input wasn't wanted.
    /// </summary>
    private static async Task WriteInputAsync(StreamWriter input, string? standardInput)
    {
        try
        {
            if (!string.IsNullOrEmpty(standardInput)) await input.WriteAsync(standardInput).ConfigureAwait(false);
            input.Close();
        }
        catch (IOException)
        {
            // The child closed its input before reading it: nothing to hand over.
        }
    }

    /// <summary>The end of a run's output, as much as fits, for an error that quotes it.</summary>
    public static string Tail(string text, int maxChars = 3000) =>
        text.Length <= maxChars ? text.Trim() : $"...\n{text[^maxChars..].Trim()}";

    /// <summary>A run's output cut to a size the model can read, saying how much was left out.</summary>
    public static string Truncate(string text, int maxChars = 12_000) =>
        text.Length <= maxChars ? text : $"{text[..maxChars]}\n... [truncated {text.Length - maxChars} chars]";
}
