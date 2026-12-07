using System.Diagnostics.CodeAnalysis;
using LouisAgent.Core.Audit.Integrity;

namespace LouisAgent.Core.Audit.Files.Segments;

/// <summary>The last line of an audit file, read strictly, so the next line chains on from the file's end.</summary>
internal static class AuditTail
{
    private const int Chunk = 4096;
    private const byte NewLine = (byte)'\n';

    /// <summary>The file's last line, or false when the file doesn't end in a whole audit line.</summary>
    public static bool TryReadLast(string path, [NotNullWhen(true)] out AuditLine? last)
    {
        last = null;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long end = file.Length;
        if (end == 0) return false;

        file.Position = end - 1;
        if (file.ReadByte() != NewLine) return false;

        long start = StartOfLineBefore(file, end - 1);
        byte[] line = new byte[end - 1 - start];
        file.Position = start;
        file.ReadExactly(line);
        return AuditEnvelope.TryRead(line, out last, out _);
    }

    // Steps back a chunk at a time from the newline that ends the last line, to the newline before it or the start.
    private static long StartOfLineBefore(FileStream file, long newline)
    {
        byte[] chunk = new byte[Chunk];
        for (long before = newline; before > 0;)
        {
            int size = (int)Math.Min(Chunk, before);
            file.Position = before - size;
            file.ReadExactly(chunk, 0, size);
            int at = Array.LastIndexOf(chunk, NewLine, size - 1, size);
            if (at >= 0) return before - size + at + 1;

            before -= size;
        }

        return 0;
    }
}
