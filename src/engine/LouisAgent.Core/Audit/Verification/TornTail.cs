namespace LouisAgent.Core.Audit.Verification;

/// <summary>The record's last line, left without its end by a write cut off, kept as the bytes it is.</summary>
/// <param name="File">The month's file it ends, by its name in the audit folder.</param>
/// <param name="Line">Its line in that file, counted from 1.</param>
/// <param name="Offset">Where its bytes start in the file.</param>
/// <param name="Length">How many bytes it holds.</param>
public sealed record TornTail(string File, int Line, long Offset, int Length);
