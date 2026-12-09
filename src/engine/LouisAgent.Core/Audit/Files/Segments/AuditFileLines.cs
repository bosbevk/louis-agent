namespace LouisAgent.Core.Audit.Files.Segments;

/// <summary>
/// Reads an audit file one line at a time, as the bytes on the disk are, while a writer may still be appending; a
/// month's file is never read whole into memory.
/// </summary>
internal static class AuditFileLines
{
    private const byte NewLine = (byte)'\n';
    private const int BufferSize = 64 * 1024;

    /// <summary>The file's lines in order, its last one marked when no newline ended it.</summary>
    public static IEnumerable<FileLine> Of(string path) => From(path, 0);

    /// <summary>Reads whole and torn lines beginning at a previously checked byte offset.</summary>
    public static IEnumerable<FileLine> From(string path, long offset)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, BufferSize);
        file.Position = offset;
        using var line = new MemoryStream();
        int number = 0;
        long start = offset;

        for (int next = file.ReadByte(); next >= 0; next = file.ReadByte())
        {
            if (next != NewLine)
            {
                line.WriteByte((byte)next);
                continue;
            }

            yield return new FileLine(++number, start, line.ToArray(), Whole: true);
            start = file.Position;
            line.SetLength(0);
        }

        // Bytes after the last newline are a line a write didn't finish.
        if (line.Length > 0) yield return new FileLine(++number, start, line.ToArray(), Whole: false);
    }
}
