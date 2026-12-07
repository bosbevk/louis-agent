using LouisAgent.Core.Audit.Files.Segments;

namespace LouisAgent.Core.Tests.Audit.Files.Segments;

/// <summary>Which month's file a moment writes to, and which file in a folder is the newest month.</summary>
public class AuditMonthsTests
{
    /// <summary>The month is UTC's, so a moment just after midnight in a later zone is still last month.</summary>
    [Test]
    public void TheFile_IsNamedForTheUtcMonth()
    {
        var earlyInDecemberAtTwo = new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.FromHours(2));

        Assert.That(AuditMonths.FileName(earlyInDecemberAtTwo), Is.EqualTo("audit-2026-11.jsonl"));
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
            Assert.That(AuditMonths.Target(folder, null, november),
                Is.EqualTo(Path.Combine(folder, "audit-2026-11.jsonl")));
            Assert.That(AuditMonths.Target(folder, october, november),
                Is.EqualTo(Path.Combine(folder, "audit-2026-11.jsonl")));
            Assert.That(AuditMonths.Target(folder, december, november), Is.EqualTo(december));
        });
    }

    /// <summary>The newest month's file is found, and files that aren't the record's are passed over.</summary>
    [Test]
    public void TheLatest_IsTheNewestMonthsFile()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("audit-months-");
        try
        {
            string empty = AuditMonths.Latest(folder.FullName) ?? "none";
            foreach (string name in (string[])["audit-2026-10.jsonl", "audit-2026-11.jsonl", "usage-2026-12.jsonl"])
                File.WriteAllText(Path.Combine(folder.FullName, name), "");
            File.WriteAllText(Path.Combine(folder.FullName, "append.lock"), "");

            Assert.Multiple(() =>
            {
                Assert.That(empty, Is.EqualTo("none"));
                Assert.That(AuditMonths.Latest(folder.FullName),
                    Is.EqualTo(Path.Combine(folder.FullName, "audit-2026-11.jsonl")));
            });
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
