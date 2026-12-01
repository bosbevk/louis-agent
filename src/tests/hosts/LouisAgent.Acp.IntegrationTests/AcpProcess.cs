using System.Diagnostics;
using System.Text.Json;

namespace LouisAgent.Acp.IntegrationTests;

/// <summary>
/// The test ACP program as a process of its own, Rider's side of its pipes: lines go in on stdin, and every line it
/// writes to stdout and stderr is kept, so the test can wait for a reply and read the order things came in.
/// </summary>
internal sealed class AcpProcess : IDisposable
{
    /// <summary>How long a reply or a line may take to come.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly Process _process;
    private readonly List<string> _lines = [];
    private readonly List<string> _errors = [];
    private readonly Lock _gate = new();

    /// <summary>Holds the process, before it is started.</summary>
    private AcpProcess(Process process) => _process = process;

    /// <summary>Every line it has written to stdout, in order.</summary>
    public List<string> Lines
    {
        get
        {
            lock (_gate) return [.. _lines];
        }
    }

    /// <summary>Everything it has written to stderr, for a failure's message.</summary>
    public string Errors
    {
        get
        {
            lock (_gate) return string.Join('\n', _errors);
        }
    }

    /// <summary>How the process ended.</summary>
    public int ExitCode => _process.ExitCode;

    /// <summary>
    /// Starts the program beside the tests, in <paramref name="folder"/>, with its pipes held; the folder is given the
    /// appsettings.json a program's own folder holds, since a console host started without one refuses.
    /// </summary>
    public static AcpProcess Start(string folder)
    {
        File.WriteAllText(Path.Combine(folder, "appsettings.json"), "{}");

        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "LouisAgent.Acp.TestHost.dll"));
        // On Windows a group of its own, so Ctrl+Break can be aimed at it and not at the tests.
        if (OperatingSystem.IsWindows()) start.CreateNewProcessGroup = true;

        var running = new AcpProcess(new Process { StartInfo = start });
        running.Listen();
        return running;
    }

    /// <summary>Sends one line, as Rider writes a message.</summary>
    public void Send(string line)
    {
        _process.StandardInput.WriteLine(line);
        _process.StandardInput.Flush();
    }

    /// <summary>Waits for the reply to the request with this id.</summary>
    public async Task<string> WaitForReplyAsync(int id)
    {
        await WaitUntilAsync(() => Lines.Any(line => IsReplyTo(line, id)), $"a reply to request {id}");
        return Lines.First(line => IsReplyTo(line, id));
    }

    /// <summary>Waits for a line on stderr.</summary>
    public Task WaitForErrorLineAsync(string line) => WaitUntilAsync(() => Errors.Contains(line), line);

    /// <summary>
    /// Asks the process to stop the way its operating system does: SIGTERM on Linux and macOS, as Docker and systemd
    /// send it, and Ctrl+Break on Windows, where no other process can send SIGTERM.
    /// </summary>
    public void AskToStop()
    {
        if (OperatingSystem.IsWindows())
        {
            Outside.Tool(ConsoleBreak.TrySend(_process.Id),
                "Ctrl+Break needs a console the tests and the server share");
            return;
        }

        var kill = new ProcessStartInfo("kill") { UseShellExecute = false };
        kill.ArgumentList.Add("-TERM");
        kill.ArgumentList.Add(_process.Id.ToString());
        using var sent = Process.Start(kill)!;
        sent.WaitForExit();
    }

    /// <summary>Whether the process ended within <paramref name="allowance"/>.</summary>
    public async Task<bool> EndsWithinAsync(TimeSpan allowance)
    {
        using var timer = new CancellationTokenSource(allowance);
        try
        {
            await _process.WaitForExitAsync(timer.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Ends the process if the test left it running.</summary>
    public void Dispose()
    {
        if (!_process.HasExited) _process.Kill(entireProcessTree: true);
        _process.Dispose();
    }

    /// <summary>Starts the process and keeps every line it writes.</summary>
    private void Listen()
    {
        _process.OutputDataReceived += (_, line) => Keep(_lines, line.Data);
        _process.ErrorDataReceived += (_, line) => Keep(_errors, line.Data);
        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>Keeps one line, under the lock, unless the pipe has closed.</summary>
    private void Keep(List<string> into, string? line)
    {
        if (line is null) return;
        lock (_gate) into.Add(line);
    }

    /// <summary>Waits until a condition holds, failing with what was awaited when it never does.</summary>
    private async Task WaitUntilAsync(Func<bool> condition, string awaited)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(20);
        Assert.That(condition(), Is.True, $"waited for {awaited}; stderr:\n{Errors}");
    }

    /// <summary>Whether a line of stdout is the reply to the request with this id.</summary>
    private static bool IsReplyTo(string line, int id)
    {
        if (!line.StartsWith('{')) return false;
        var root = JsonDocument.Parse(line).RootElement;
        return root.TryGetProperty("id", out var replyId) && replyId.ValueKind == JsonValueKind.Number &&
               replyId.GetInt32() == id;
    }
}
