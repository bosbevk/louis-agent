using LouisAgent.Core.Audit.Files.Segments;

namespace LouisAgent.Core.Tests.Audit.Files.Segments;

/// <summary>Which month's file a moment writes to, and which file in a folder is the newest month.</summary>
public class AuditSegmentsTests
{
    /// <summary>The month is UTC's, so a moment just after midnight in a later zone is still last month.</summary>
    [Test]
    public void TheFile_IsNamedForTheUtcMonth()
    {
        var earlyInDecemberAtTwo = new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.FromHours(2));

        Assert.That(AuditSegments.FileName(earlyInDecemberAtTwo), Is.EqualTo("audit-2026-11.jsonl"));
    }

    /// <summary>A write goes to its own month, or a newer month's file already there, never back a month.</summary>
    [Test]
    public void AWrite_NeverGoesBackAMonth()
    {
        string folder = Path.Combine("logs", "audit");
        var november = new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero);
        string october = Path.Combine(folder, "audit-2026-10.jsonl");
        string december = Path.Combine(folder, "audit-2026-12.jsonl");

        Assert.Multiple(() =>
        {
            Assert.That(AuditSegments.Target(folder, null, november),
                Is.EqualTo(Path.Combine(folder, "audit-2026-11.jsonl")));
            Assert.That(AuditSegments.Target(folder, october, november),
                Is.EqualTo(Path.Combine(folder, "audit-2026-11.jsonl")));
            Assert.That(AuditSegments.Target(folder, december, november), Is.EqualTo(december));
        });
    }

    /// <summary>A write stays in its month's newest segment, a .2 past the month's first file.</summary>
    [Test]
    public void AWrite_StaysInTheMonthsNewestSegment()
    {
        string folder = Path.Combine("logs", "audit");
        var november = new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero);
        string second = Path.Combine(folder, "audit-2026-11.2.jsonl");

        Assert.That(AuditSegments.Target(folder, second, november), Is.EqualTo(second));
    }

    /// <summary>Every segment is found, ordered by value, and a file that is no segment is passed over.</summary>
    [Test]
    public void All_AreTheSegmentsInTheirOrder()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("audit-segments-");
        try
        {
            string[] names =
            [
                "audit-2026-11.10.jsonl", "audit-2026-12.jsonl", "audit-2026-11.2.jsonl", "audit-2026-11.jsonl",
                "audit-2026-11.02.jsonl",
            ];
            foreach (string name in names) File.WriteAllText(Path.Combine(folder.FullName, name), "");

            Assert.That(AuditSegments.All(folder.FullName).Select(Path.GetFileName), Is.EqualTo((string[])
            [
                "audit-2026-11.jsonl", "audit-2026-11.2.jsonl", "audit-2026-11.10.jsonl", "audit-2026-12.jsonl",
            ]));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>The newest month's file is found, and files that aren't the record's are passed over.</summary>
    [Test]
    public void TheLatest_IsTheNewestMonthsFile()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("audit-months-");
        try
        {
            string empty = AuditSegments.Latest(folder.FullName) ?? "none";
            foreach (string name in (string[])["audit-2026-10.jsonl", "audit-2026-11.jsonl", "usage-2026-12.jsonl"])
                File.WriteAllText(Path.Combine(folder.FullName, name), "");
            File.WriteAllText(Path.Combine(folder.FullName, "append.lock"), "");

            Assert.Multiple(() =>
            {
                Assert.That(empty, Is.EqualTo("none"));
                Assert.That(AuditSegments.Latest(folder.FullName),
                    Is.EqualTo(Path.Combine(folder.FullName, "audit-2026-11.jsonl")));
            });
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
