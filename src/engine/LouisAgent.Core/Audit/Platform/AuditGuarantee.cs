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
    /// <summary>
    /// Linux on a supported file system: <c>fsync</c> on the file and its folder, durable as far as the storage
    /// stack beneath honours the flushes, which the framework can't check.
    /// </summary>
    public static readonly AuditGuarantee Full = new(true, true, true);

    /// <summary>
    /// Windows and the rest: write-through and a flush the OS acknowledges, with neither the disk's cache nor a new
    /// file's name established.
    /// </summary>
    public static readonly AuditGuarantee Acknowledged = new(true, false, false);

    /// <summary>Whether every fact holds.</summary>
    public bool IsFull => DataAcknowledged && ReachesPersistentMedia && NewNamesDurable;

    /// <summary>
    /// The guarantee a folder's file system gives under this OS. A file system that can't be read is given only the
    /// weaker one.
    /// </summary>
    public static AuditGuarantee ForFolder(string folder)
    {
        try
        {
            // Under Linux the name is the mount's own, read from /proc/self/mountinfo: "ext4", "cifs", "9p".
            return For(OperatingSystem.IsLinux(), new DriveInfo(folder).DriveFormat);
        }
        catch (Exception unread) when (unread is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return Acknowledged;
        }
    }

    /// <summary>
    /// Full only under Linux, on a supported file system, read by its type and never its device. A network share, a
    /// virtual machine's shared folder, an overlay or memory may answer fsync without the data or a new name
    /// reaching a disk.
    /// </summary>
    public static AuditGuarantee For(bool linux, string? fileSystem) =>
        linux && fileSystem is not null && SupportedFileSystems.Contains(fileSystem) ? Full : Acknowledged;

    /// <summary>
    /// The Linux file systems whose fsync is documented to send the flush to the device beneath, by the names their
    /// mounts give.
    /// </summary>
    private static readonly HashSet<string> SupportedFileSystems = new(StringComparer.Ordinal)
    {
        "ext2",
        "ext3",
        "ext4",
        "xfs",
        "btrfs"
    };
}
