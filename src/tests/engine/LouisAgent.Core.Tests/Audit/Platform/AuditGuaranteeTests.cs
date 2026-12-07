using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Tests.Audit.Platform;

/// <summary>
/// What a flushed write gives, as three facts apart: the full guarantee only on a local disk under Linux, and
/// anywhere else only the acknowledgement of the flush, never passed off as the full one.
/// </summary>
public class AuditGuaranteeTests
{
    /// <summary>The full guarantee holds every fact, the weaker one only the OS's acknowledgement.</summary>
    [Test]
    public void TheTwoGuarantees_SayEachFactApart()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AuditGuarantee.Full.IsFull, Is.True);
            Assert.That(AuditGuarantee.Acknowledged, Is.EqualTo(new AuditGuarantee(
                DataAcknowledged: true, ReachesPersistentMedia: false, NewNamesDurable: false)));
            Assert.That(AuditGuarantee.Acknowledged.IsFull, Is.False);
        });
    }

    /// <summary>
    /// Only a local disk's file system under Linux gets the full guarantee. A network share, a virtual machine's
    /// shared folder, an overlay, memory, or a file system that couldn't be read is acknowledged only.
    /// </summary>
    [TestCase(true, "ext4", true)]
    [TestCase(true, "ext3", true)]
    [TestCase(true, "ext2", true)]
    [TestCase(true, "xfs", true)]
    [TestCase(true, "btrfs", true)]
    [TestCase(true, "cifs", false)]
    [TestCase(true, "smb3", false)]
    [TestCase(true, "nfs", false)]
    [TestCase(true, "9p", false)]
    [TestCase(true, "virtiofs", false)]
    [TestCase(true, "fuse", false)]
    [TestCase(true, "overlay", false)]
    [TestCase(true, "tmpfs", false)]
    [TestCase(true, "EXT4", false)]
    [TestCase(true, null, false)]
    [TestCase(false, "ext4", false)]
    [TestCase(false, "NTFS", false)]
    public void TheFullGuarantee_IsALocalLinuxDisksAlone(bool linux, string? fileSystem, bool full) =>
        Assert.That(AuditGuarantee.For(linux, fileSystem).IsFull, Is.EqualTo(full));

    /// <summary>A folder whose file system can't be read is acknowledged only.</summary>
    [Test]
    public void AFolderThatCantBeRead_IsAcknowledgedOnly() =>
        Assert.That(AuditGuarantee.ForFolder("\0"), Is.EqualTo(AuditGuarantee.Acknowledged));

    /// <summary>Anywhere but Linux, no folder gets the full guarantee.</summary>
    [Test]
    public void OffLinux_NoFolder_IsFull()
    {
        if (OperatingSystem.IsLinux()) Assert.Ignore("This machine is Linux; the table holds Linux's folders.");

        Assert.That(AuditGuarantee.ForFolder(Path.GetTempPath()).IsFull, Is.False);
    }
}
