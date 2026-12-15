namespace LouisAgent.AuditCheck.Messages.Holes.Writers;

/// <summary>
/// A writer, its lines and what it claimed: the system, the store it kept its record in, the file system it read, and
/// three guarantees as yes or no.
/// </summary>
public sealed record WriterClaimedHoles(
    string Writer,
    long Lines,
    string Os,
    string Store,
    string FileSystem,
    string Acknowledged,
    string ReachesMedia,
    string NamesDurable);
