namespace LouisAgent.Core.Audit.Platform;

/// <summary>
/// What a flushed audit write is known to give on this machine, as three facts apart, so a weaker guarantee is said
/// and never passed off as the full one.
/// </summary>
/// <param name="DataAcknowledged">The OS acknowledged that the file's data was flushed.</param>
/// <param name="ReachesPersistentMedia">The flush is documented to reach past the disk's own cache.</param>
/// <param name="NewNamesDurable">A new file's name is made durable before its first write returns.</param>
public sealed record AuditGuarantee(bool DataAcknowledged, bool ReachesPersistentMedia, bool NewNamesDurable)
{
    /// <summary>Linux: <c>fsync</c> on the file, documented to reach past the disk's cache, and its folder.</summary>
    public static readonly AuditGuarantee Full = new(true, true, true);

    /// <summary>
    /// Windows and the rest: write-through and a flush the OS acknowledges, with neither the disk's cache nor a new
    /// file's name established.
    /// </summary>
    public static readonly AuditGuarantee Acknowledged = new(true, false, false);

    /// <summary>Whether every fact holds.</summary>
    public bool IsFull => DataAcknowledged && ReachesPersistentMedia && NewNamesDurable;

    /// <summary>The guarantee of the OS this process runs on.</summary>
    public static AuditGuarantee ForThisMachine() => OperatingSystem.IsLinux() ? Full : Acknowledged;
}
