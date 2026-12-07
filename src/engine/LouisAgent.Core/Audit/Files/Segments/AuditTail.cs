using LouisAgent.Core.Audit.Integrity;

namespace LouisAgent.Core.Audit.Files.Segments;

/// <summary>
/// How an audit segment ends: its last whole line, read strictly, and the torn bytes a cut-off write left after it.
/// A segment with no whole line is torn whole, even one with nothing in it.
/// </summary>
internal static class AuditTail
{
    private const int Chunk = 4096;
    private const byte NewLine = (byte)'\n';
    private const long None = -1;

    /// <summary>
    /// The segment's last whole line and the torn bytes after it, each null when there is none; false when its last
    /// whole line doesn't read, since that line was changed, not torn.
    /// </summary>
    public static bool TryReadEnd(string path, out AuditLine? last, out TornBytes? torn)
    {
        last = null;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long newline = LastNewLineBefore(file, file.Length);

        // What follows the last newline is torn, and with no newline at all, everything is, even nothing.
        long tornStart = newline + 1;
        torn = tornStart < file.Length || newline == None ? TornFrom(file, path, tornStart) : null;
        if (newline == None) return true;

        long lineStart = LastNewLineBefore(file, newline) + 1;
        return AuditEnvelope.TryRead(Bytes(file, lineStart, newline), out last, out _);
    }

    // The bytes from where the tear starts to the segment's end, named by the segment's file.
    private static TornBytes TornFrom(FileStream file, string path, long start) =>
        TornBytes.Of(Path.GetFileName(path), start, Bytes(file, start, file.Length));

    // The bytes from start up to, but not taking, end.
    private static byte[] Bytes(FileStream file, long start, long end)
    {
        byte[] bytes = new byte[end - start];
        file.Position = start;
        file.ReadExactly(bytes);
        return bytes;
    }

    // Steps back a chunk at a time from before, to the last newline ahead of it, or None at the start.
    private static long LastNewLineBefore(FileStream file, long before)
    {
        byte[] chunk = new byte[Chunk];
        while (before > 0)
        {
            int size = (int)Math.Min(Chunk, before);
            file.Position = before - size;
            file.ReadExactly(chunk, 0, size);
            int at = Array.LastIndexOf(chunk, NewLine, size - 1, size);
            if (at >= 0) return before - size + at;

            before -= size;
        }

        return None;
    }
}
