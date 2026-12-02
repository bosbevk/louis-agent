using System.Globalization;

namespace LouisAgent.Abstractions.Measures;

/// <summary>
/// A size in bytes, written the way a person reads it: in the largest unit it fills exactly to two decimals, as
/// "5 MB", "1.5 MB" or "512 KB", and in bytes when no unit holds it exactly, so a limit is never said rounder than it
/// is.
/// </summary>
/// <remarks>
/// A value type for the idea (Ask the type): the fetcher's limit, the fetch tool's description and its error all
/// write a size the same way, from here, rather than each dividing by a megabyte where it stands.
/// </remarks>
/// <param name="Bytes">The size, in bytes.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record ByteSize(long Bytes)
{
    /// <summary>A kilobyte, 1,024 bytes.</summary>
    private const long Kilobyte = 1L << 10;

    /// <summary>A gigabyte, 1,073,741,824 bytes.</summary>
    private const long Gigabyte = 1L << 30;

    /// <summary>The units a size is written in, largest first, each 1024 of the next.</summary>
    private static readonly (string Name, long Bytes)[] Units = [("GB", Gigabyte), ("MB", Megabyte), ("KB", Kilobyte)];

    /// <summary>How finely a written size is split: hundredths, two decimals.</summary>
    private const int Hundredths = 100;

    /// <summary>
    /// A measured size, a file's or an upload's, said about and rounded up, so one just over a limit never reads as
    /// the limit: whole kilobytes under a megabyte, and megabytes to one place from one, as <c>2 KB</c> or
    /// <c>20.1 MB</c>.
    /// </summary>
    public string About => Bytes < Megabyte
        ? string.Create(CultureInfo.InvariantCulture, $"{Math.Ceiling(Bytes / (decimal)Kilobyte):#,0} KB")
        : string.Create(CultureInfo.InvariantCulture, $"{Math.Ceiling(Bytes * 10m / Megabyte) / 10:#,0.0} MB");

    /// <summary>A megabyte, 1,048,576 bytes.</summary>
    public const long Megabyte = 1L << 20;

    /// <summary>The size as the model and a person read it.</summary>
    public string Text
    {
        get
        {
            // The largest unit the size fills and holds to two decimals; what's left over is checked, not the whole,
            // so the largest size never overflows.
            var (name, unit) = Units.FirstOrDefault(u =>
                Bytes >= u.Bytes && Bytes % u.Bytes * Hundredths % u.Bytes == 0);
            return name is null
                ? string.Create(CultureInfo.InvariantCulture, $"{Bytes:#,0} B")
                : string.Create(CultureInfo.InvariantCulture, $"{(decimal)Bytes / unit:#,0.##} {name}");
        }
    }
}
