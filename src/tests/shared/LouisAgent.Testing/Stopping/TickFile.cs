using System.Diagnostics;

namespace LouisAgent.Testing.Stopping;

/// <summary>A file a running program adds a line to every second, so a test sees whether it still runs.</summary>
public sealed class TickFile(string folder)
{
    /// <summary>The file's name in the folder the program runs in.</summary>
    public const string Name = "ticks.txt";

    /// <summary>How long the first tick may take, an interpreter's start included.</summary>
    private static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(30);

    /// <summary>Longer than two ticks, so a program that runs is seen to.</summary>
    private static readonly TimeSpan Watched = TimeSpan.FromSeconds(3);

    private readonly FileInfo _file = new(Path.Combine(folder, Name));

    /// <summary>A bash loop that ticks this many times, a second apart.</summary>
    public static string BashLoop(int times) =>
        $"for i in $(seq 1 {times}); do echo tick >> {Name}; sleep 1; done";

    /// <summary>A PowerShell loop that ticks this many times, a second apart.</summary>
    public static string PowerShellLoop(int times) =>
        $"1..{times} | ForEach-Object {{ Add-Content {Name} tick; Start-Sleep 1 }}";

    /// <summary>A Python loop that ticks this many times, a second apart.</summary>
    public static string PythonLoop(int times) =>
        $"""
         import time
         for i in range({times}):
             with open("{Name}", "a") as ticks: ticks.write("tick\n")
             time.sleep(1)
         """;

    /// <summary>Waits for the program's first tick, longer than usual for one that is built first.</summary>
    public async Task WaitForFirstTickAsync(TimeSpan? limit = null)
    {
        using var late = new CancellationTokenSource(limit ?? StartLimit);
        while (Length == 0) await Task.Delay(TimeSpan.FromMilliseconds(50), late.Token);
    }

    /// <summary>Whether the program still adds to the file, watched for a few seconds.</summary>
    public async Task<bool> IsGrowingAsync()
    {
        long before = Length;
        await Task.Delay(Watched);
        return Length > before;
    }

    /// <summary>
    /// Whether the program ticks no more within this long, for one that is stopped from another process, so a tick or
    /// two may still come.
    /// </summary>
    public async Task<bool> StopsGrowingAsync(TimeSpan limit)
    {
        var watch = Stopwatch.StartNew();
        while (await IsGrowingAsync())
            if (watch.Elapsed > limit)
                return false;
        return true;
    }

    /// <summary>How much the program has written so far.</summary>
    private long Length
    {
        get
        {
            _file.Refresh();
            return _file.Exists ? _file.Length : 0;
        }
    }
}
