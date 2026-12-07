using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Tests.Audit.Platform;

/// <summary>
/// What a flushed write gives, as three facts apart: the full guarantee on Linux, and on any other OS only the
/// acknowledgement of the flush, never passed off as the full one.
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

    /// <summary>Only Linux is given the full guarantee.</summary>
    [Test]
    public void TheFullGuarantee_IsLinuxsAlone() =>
        Assert.That(AuditGuarantee.ForThisMachine().IsFull, Is.EqualTo(OperatingSystem.IsLinux()));
}
