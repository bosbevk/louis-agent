using LouisAgent.Core.Audit.Files.Segments;

namespace LouisAgent.Core.Tests.Audit.Files.Segments;

/// <summary>
/// A segment's name read as its month and number and written back the same, a name that isn't one passed over, and
/// segments ordered by value, never by how their names spell.
/// </summary>
public class AuditSegmentTests
{
    /// <summary>A month's first segment has no number in its name, and every later one does, from 2 upward.</summary>
    [TestCase("audit-2026-11.jsonl", 2026, 11, 1)]
    [TestCase("audit-2026-11.2.jsonl", 2026, 11, 2)]
    [TestCase("audit-2026-11.10.jsonl", 2026, 11, 10)]
    public void AName_ReadsAsItsMonthAndNumber_AndIsWrittenBackTheSame(string name, int year, int month, int number)
    {
        bool read = AuditSegment.TryParse(name, out AuditSegment? segment);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(segment, Is.EqualTo(new AuditSegment(year, month, number)));
            Assert.That(segment?.FileName, Is.EqualTo(name));
        });
    }

    /// <summary>A name the writer would never give is no segment, so no stray file joins the chain.</summary>
    [TestCase("audit-2026-11.1.jsonl")]
    [TestCase("audit-2026-11.02.jsonl")]
    [TestCase("audit-2026-11.0.jsonl")]
    [TestCase("audit-2026-13.jsonl")]
    [TestCase("audit-2026-00.jsonl")]
    [TestCase("audit-2026-1.jsonl")]
    [TestCase("audit-26-11.jsonl")]
    [TestCase("audit-2026-11.jsonl.tmp")]
    [TestCase("audit-2026-11.2.json")]
    [TestCase("audit-2026-11.-2.jsonl")]
    [TestCase("usage-2026-11.jsonl")]
    public void AnotherName_IsNoSegment(string name)
    {
        Assert.That(AuditSegment.TryParse(name, out _), Is.False);
    }

    /// <summary>Segments order by month, then number: a .2 after its month's first, a .10 after its .9.</summary>
    [Test]
    public void Segments_OrderByValue()
    {
        AuditSegment[] spelled =
        [
            new(2026, 12, 1), new(2026, 11, 10), new(2026, 11, 1), new(2026, 11, 9), new(2026, 11, 2),
        ];

        Assert.That(spelled.Order().Select(segment => segment.FileName), Is.EqualTo((string[])
        [
            "audit-2026-11.jsonl", "audit-2026-11.2.jsonl", "audit-2026-11.9.jsonl", "audit-2026-11.10.jsonl",
            "audit-2026-12.jsonl",
        ]));
    }

    /// <summary>The segment after one is its month's next number.</summary>
    [Test]
    public void TheNextSegment_IsTheMonthsNextNumber()
    {
        Assert.That(new AuditSegment(2026, 11, 1).Next, Is.EqualTo(new AuditSegment(2026, 11, 2)));
    }
}
