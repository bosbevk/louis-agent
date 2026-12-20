using Microsoft.AspNetCore.Http;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Servers.Resources;

/// <summary>
/// What the made-up server answers a read with: a text, a picture, nothing there, a picture too large for a reply,
/// and a wish for another round.
/// </summary>
internal static class MadeUpResources
{
    /// <summary>The address a test reads, which no line the model reads may hold.</summary>
    public const string Address = "file:///secret/gate.jpg";

    /// <summary>The first bytes of a JPEG, and a few after them: a picture as small as one can be said to be.</summary>
    public static ReadOnlyMemory<byte> JpegBytes { get; } =
        new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 74, 70, 73, 70 };

    /// <summary>A read's answer of this one text, at this address.</summary>
    public static ReadResourceResult Text(string uri, string text) => new()
    {
        Contents =
        [
            new TextResourceContents
            {
                Uri = uri,
                MimeType = "text/plain",
                Text = text,
            },
        ],
    };

    /// <summary>A read's answer of a JPEG, at this address.</summary>
    public static ReadResourceResult Jpeg(string uri) => Blob(uri, JpegBytes);

    /// <summary>A read's answer of a JPEG that holds more bytes than this.</summary>
    public static ReadResourceResult JpegOver(string uri, long bytes) => Blob(uri, new byte[bytes + 1]);

    /// <summary>What a server answers when it has nothing at the address, in this protocol error's code.</summary>
    public static Func<ReadResourceRequestParams, CancellationToken, Task<ReadResourceResult>> NothingThere(
        McpErrorCode code, string said = "nothing at that address") =>
        (_, _) => throw new McpProtocolException(said, code);

    /// <summary>Answers a read with a wish for another round, and lets every other request through.</summary>
    public static Task AskForAnotherRound(HttpContext context, RequestDelegate next) =>
        MadeUpServer.AsksOf(context) == RequestMethods.ResourcesRead
            ? MadeUpServer.WriteResultAsync(context, """{"resultType":"input_required","requestState":"round 2"}""")
            : next(context);

    /// <summary>A read's answer of these bytes as a JPEG.</summary>
    private static ReadResourceResult Blob(string uri, ReadOnlyMemory<byte> bytes) => new()
    {
        Contents = [BlobResourceContents.FromBytes(bytes, uri, "image/jpeg")],
    };
}
