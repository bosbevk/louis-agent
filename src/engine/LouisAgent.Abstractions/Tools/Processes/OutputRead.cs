using System.Text;

namespace LouisAgent.Abstractions.Tools.Processes;

/// <summary>
/// One output of a running program, read as it comes and kept exactly as the program wrote it. Letting it go stops the
/// reading, which matters when a program that couldn't be stopped still writes to it.
/// </summary>
internal sealed class OutputRead : IDisposable
{
    /// <summary>How many characters one read may bring.</summary>
    private const int BufferSize = 4096;

    private readonly CancellationTokenSource _letGo = new();
    private readonly StringBuilder _text = new();

    /// <summary>Starts reading the output.</summary>
    public OutputRead(StreamReader output) => Ended = ReadAsync(output, _letGo.Token);

    /// <summary>Ends once the output is closed by every program that holds it, or is let go.</summary>
    public Task Ended { get; }

    /// <summary>What has been read so far.</summary>
    public string Text
    {
        get
        {
            lock (_text) return _text.ToString();
        }
    }

    /// <summary>Reads no more of the output.</summary>
    public void Dispose()
    {
        _letGo.Cancel();
        _letGo.Dispose();
    }

    /// <summary>Reads the output to its end, or until it is let go.</summary>
    private async Task ReadAsync(StreamReader output, CancellationToken letGo)
    {
        // The reader keeps the first bytes of a character whose last ones haven't come yet.
        using var reader = output;
        char[] buffer = new char[BufferSize];
        try
        {
            int read;
            while ((read = await reader.ReadAsync(buffer, letGo).ConfigureAwait(false)) > 0)
                Keep(buffer.AsSpan(0, read));
        }
        catch (OperationCanceledException)
        {
            // Let go: what came so far is kept.
        }
    }

    /// <summary>Adds what one read brought.</summary>
    private void Keep(ReadOnlySpan<char> read)
    {
        lock (_text) _text.Append(read);
    }
}
