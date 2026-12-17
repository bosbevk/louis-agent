using System.Text;
using LouisAgent.Abstractions.Tools.Processes;

namespace LouisAgent.Core.Tests.Abstractions.Tools.Processes;

/// <summary>A program's output is kept exactly as it wrote it, however the system cuts it into reads.</summary>
public class OutputReadTests
{
    /// <summary>A letter whose bytes come in separate reads is kept whole, and so is each line end.</summary>
    [Test]
    public async Task ALetterSplitAcrossReads_IsKeptWhole()
    {
        const string written = "sê die reën\r\n‘wêreld’ 🌧\n";
        using var bytes = new OneByteAtATime(Encoding.UTF8.GetBytes(written));
        using var read = new OutputRead(new StreamReader(bytes, Encoding.UTF8));

        await read.Ended;

        Assert.That(read.Text, Is.EqualTo(written));
    }

    /// <summary>An output something still holds open stops being read when it is let go, and keeps what came.</summary>
    [Test]
    public async Task AnOutputLetGo_IsReadNoMore()
    {
        var read = new OutputRead(new StreamReader(new NeverClosed("printed"u8.ToArray()), Encoding.UTF8));

        read.Dispose();
        await read.Ended.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.That(read.Text, Is.EqualTo("printed"));
    }

    /// <summary>A stream that hands over one byte a read, as a slow pipe may.</summary>
    private sealed class OneByteAtATime(byte[] bytes) : MemoryStream(bytes)
    {
        /// <inheritdoc />
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..1], cancellationToken);
    }

    /// <summary>A stream that hands over its bytes and then waits for more that never come.</summary>
    private sealed class NeverClosed(byte[] bytes) : MemoryStream(bytes)
    {
        /// <inheritdoc />
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            int read = await base.ReadAsync(buffer, cancellationToken);
            if (read == 0) await Task.Delay(Timeout.Infinite, cancellationToken);
            return read;
        }
    }
}
