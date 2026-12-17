using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// One reply from a server, read whole up to the most bytes a reply may hold; the read that passes it fails.
/// </summary>
/// <remarks>
/// Decorator: whoever reads the reply, all at once or as it streams, reads a plain stream and can't forget the cap.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/decorator">Decorator</seealso>
internal sealed class CappedReply(Stream reply, string server, McpServerLimits limits) : Stream
{
    private long _bytesRead;

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => Count(reply.Read(buffer, offset, count));

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,
        CancellationToken cancellationToken = default) => Count(await reply.ReadAsync(buffer, cancellationToken));

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <summary>Ends the reply, which gives its connection back.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing) reply.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>Adds what was just read, and fails once it is more than a reply may hold.</summary>
    private int Count(int justRead)
    {
        _bytesRead += justRead;
        if (_bytesRead <= limits.ReplyBytes) return justRead;

        // Neither an IOException nor an HttpRequestException: the SDK takes those for a broken line and asks again.
        var tooLarge = new ReplyTooLargeHoles(server, limits.ReplyBytes);
        throw new InvalidDataException(MessageText.Format(McpServersErrorMessage.ReplyTooLarge, tooLarge));
    }
}
