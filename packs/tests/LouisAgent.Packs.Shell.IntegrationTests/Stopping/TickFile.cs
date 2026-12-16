namespace LouisAgent.Packs.Shell.IntegrationTests.Stopping;

/// <summary>A file a running program adds a line to every second, so a test sees whether it still runs.</summary>
internal sealed class TickFile(string folder)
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

    /// <summary>Waits for the program's first tick.</summary>
    public async Task WaitForFirstTickAsync()
    {
        using var late = new CancellationTokenSource(StartLimit);
        while (Length == 0) await Task.Delay(TimeSpan.FromMilliseconds(50), late.Token);
    }

    /// <summary>Whether the program still adds to the file, watched for a few seconds.</summary>
    public async Task<bool> IsGrowingAsync()
    {
        long before = Length;
        await Task.Delay(Watched);
        return Length > before;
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
