using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Choices;

namespace LouisAgent.Core.Mcp.Links;

/// <summary>
/// A file a server sent, with the kind it called it: a kind a model here reads only when the server's word parses as
/// one, and the file that kind only when its first bytes say so too.
/// </summary>
/// <param name="Said">The kind the server called it, in its own words, when it said.</param>
/// <param name="Bytes">The file itself.</param>
/// <seealso href="https://mimesniff.spec.whatwg.org/#matching-an-image-type-pattern">WHATWG MIME Sniffing: matching an image type pattern</seealso>
internal sealed record ServerFile(string? Said, ReadOnlyMemory<byte> Bytes)
{
    /// <summary>A byte of a pattern that may be anything, as a WebP's size is.</summary>
    private const int AnyByte = -1;

    /// <summary>The first bytes each kind starts with, as the WHATWG's sniffing standard lists them.</summary>
    private static readonly Dictionary<FileMediaType, int[][]> Patterns = new()
    {
        [FileMediaType.Jpeg] = [[0xFF, 0xD8, 0xFF]],
        [FileMediaType.Png] = [[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]],
        [FileMediaType.Gif] = [[0x47, 0x49, 0x46, 0x38, 0x37, 0x61], [0x47, 0x49, 0x46, 0x38, 0x39, 0x61]],
        [FileMediaType.Webp] =
        [
            [0x52, 0x49, 0x46, 0x46, AnyByte, AnyByte, AnyByte, AnyByte, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50],
        ],
        [FileMediaType.Pdf] = [[0x25, 0x50, 0x44, 0x46, 0x2D]],
    };

    /// <summary>The kinds a model here reads from a file, as the model reads them.</summary>
    public static string KindsRead { get; } = string.Join(", ", SettingChoice.Names<FileMediaType>());

    /// <summary>The kind the server's word names, when it names one a model here reads.</summary>
    public FileMediaType? Kind => SettingChoice.TryParse(Said, out FileMediaType? kind) ? kind : null;

    /// <summary>Whether the file holds no bytes at all.</summary>
    public bool IsEmpty => Bytes.IsEmpty;

    /// <summary>Whether its first bytes are those of the kind the server called it.</summary>
    public bool IsItsKind => Kind is { } kind && Patterns[kind].Any(pattern => Opens(pattern, Bytes.Span));

    /// <summary>Whether these bytes start with this pattern.</summary>
    private static bool Opens(int[] pattern, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < pattern.Length) return false;

        for (int place = 0; place < pattern.Length; place++)
            if (pattern[place] != AnyByte && pattern[place] != bytes[place])
                return false;

        return true;
    }
}
