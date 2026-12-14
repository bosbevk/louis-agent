namespace LouisAgent.AuditCheck.Messages.Holes.Writers;

/// <summary>A writer and how many lines it wrote before it stated any claim.</summary>
public sealed record WriterLinesHoles(string Writer, long Lines);
