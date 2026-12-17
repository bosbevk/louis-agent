using LouisAgent.Core.Mcp.Connecting;

namespace LouisAgent.Core.Mcp.Tests.Connecting;

/// <summary>A reply is read whole up to its cap, and one byte more ends it, however it is read.</summary>
public class CappedReplyTests
{
    /// <summary>A way of reading a stream to its end, and how many bytes came.</summary>
    public delegate Task<int> Reading(Stream reply);

    /// <summary>A cap of 100 bytes.</summary>
    private static readonly McpServerLimits Limits = new() { ReplyBytes = 100 };

    /// <summary>Every way a reader may ask for bytes, in pieces smaller than the reply.</summary>
    private static readonly TestCaseData[] Readings =
    [
        new TestCaseData((Reading)ReadInPiecesAsync).SetArgDisplayNames("awaited"),
        new TestCaseData((Reading)ReadInOldPiecesAsync).SetArgDisplayNames("awaited into an array"),
        new TestCaseData((Reading)ReadBlocking).SetArgDisplayNames("blocking"),
        new TestCaseData((Reading)CopyAsync).SetArgDisplayNames("copied"),
    ];

    /// <summary>A reply as large as the cap comes whole.</summary>
    [TestCaseSource(nameof(Readings))]
    public async Task AReplyAtTheCap_ComesWhole(Reading read)
    {
        await using var reply = new CappedReply(new MemoryStream(new byte[100]), "gate", Limits);

        Assert.That(await read(reply), Is.EqualTo(100));
    }

    /// <summary>One byte past the cap ends the reading, naming the server and the cap.</summary>
    [TestCaseSource(nameof(Readings))]
    public async Task OneByteMore_EndsIt(Reading read)
    {
        await using var reply = new CappedReply(new MemoryStream(new byte[101]), "gate", Limits);

        Assert.That(async () => await read(reply), Throws.InstanceOf<InvalidDataException>()
            .With.Message.Contains("gate").And.Message.Contains("100 bytes"));
    }

    /// <summary>Ending the reply ends the one under it, which gives its connection back.</summary>
    [Test]
    public async Task EndingIt_EndsTheReplyUnderIt()
    {
        var under = new MemoryStream(new byte[1]);

        await new CappedReply(under, "gate", Limits).DisposeAsync();

        Assert.That(under.CanRead, Is.False);
    }

    /// <summary>Reads to the end, seven bytes at a time.</summary>
    private static async Task<int> ReadInPiecesAsync(Stream reply)
    {
        byte[] piece = new byte[7];
        int total = 0;
        while (await reply.ReadAsync(piece.AsMemory()) is > 0 and int read) total += read;
        return total;
    }

    /// <summary>Reads to the end by the older call, seven bytes at a time.</summary>
    private static async Task<int> ReadInOldPiecesAsync(Stream reply)
    {
        byte[] piece = new byte[7];
        int total = 0;
#pragma warning disable CA1835 // the older call is the one under test
        while (await reply.ReadAsync(piece, 0, piece.Length) is > 0 and int read) total += read;
#pragma warning restore CA1835
        return total;
    }

    /// <summary>Reads to the end without awaiting, seven bytes at a time.</summary>
    private static Task<int> ReadBlocking(Stream reply)
    {
        byte[] piece = new byte[7];
        int total = 0;
        while (reply.Read(piece) is > 0 and int read) total += read;
        return Task.FromResult(total);
    }

    /// <summary>Copies it whole, as .NET does when it buffers a reply.</summary>
    private static async Task<int> CopyAsync(Stream reply)
    {
        using var copy = new MemoryStream();
        await reply.CopyToAsync(copy);
        return (int)copy.Length;
    }
}
