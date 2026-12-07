using LouisAgent.Core.Audit.Integrity;

namespace LouisAgent.Core.Tests.Audit.Integrity;

/// <summary>Torn bytes are named by their file, offset and length, and a hash of their own no line shares.</summary>
public class TornBytesTests
{
    /// <summary>
    /// The hash is SHA-256 over a label of its own and the bytes, pinned, so the same bytes hashed as a line never
    /// give it.
    /// </summary>
    [Test]
    public void TornBytes_AreHashedUnderALabelOfTheirOwn()
    {
        byte[] bytes = """{"v":1,"se"""u8.ToArray();

        TornBytes torn = TornBytes.Of("audit-2026-11.jsonl", 120, bytes);

        Assert.Multiple(() =>
        {
            Assert.That(torn, Is.EqualTo(new TornBytes("audit-2026-11.jsonl", 120, 10,
                "5acb1398265f3a6457117ddf7ef859782eb79a8bbdbf0ea14393552592904d72")));
            Assert.That(torn.Hash, Is.Not.EqualTo(ChainHash.Of(bytes)));
        });
    }

    /// <summary>A segment cut off before it held a byte is torn too: nothing, at its start.</summary>
    [Test]
    public void NothingTorn_IsStillNamed()
    {
        Assert.That(TornBytes.Of("audit-2026-11.2.jsonl", 0, []), Is.EqualTo(new TornBytes("audit-2026-11.2.jsonl", 0,
            0, "0a3d8520f2d68756ad75c9006f76dec9554ec8ab1988bb828be92a83505d5d5a")));
    }
}
