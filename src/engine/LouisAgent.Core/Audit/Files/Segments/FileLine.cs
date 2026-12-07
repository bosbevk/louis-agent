namespace LouisAgent.Core.Audit.Files.Segments;

/// <summary>One line of an audit file as its bytes lie on the disk, and whether a newline ended it.</summary>
/// <param name="Number">Its line in the file, counted from 1.</param>
/// <param name="Offset">Where its bytes start in the file.</param>
/// <param name="Bytes">Its bytes, without the newline.</param>
/// <param name="Whole">A newline ended it; the file's last line has none when a write was cut off.</param>
internal sealed record FileLine(int Number, long Offset, byte[] Bytes, bool Whole);
