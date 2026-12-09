namespace LouisAgent.Core.Audit.Files.Checkpoints;

/// <summary>Where recovery resumes and which previously seen writers still have lock files to check.</summary>
internal sealed record AuditCheckpoint(AuditResume? Resume, string[] Writers)
{
    public const string FileName = "recovery-checkpoint.json";
}
