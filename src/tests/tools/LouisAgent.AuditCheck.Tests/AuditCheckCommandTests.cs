using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Verification;

namespace LouisAgent.AuditCheck.Tests;

/// <summary>
/// The command says its verdict in words and exits by it: 0 when the chain holds, 1 when it breaks, naming the line,
/// and 2 when the folder can't be read as a record, saying why. Every verdict on a chain says what it can't prove,
/// and a writer that claimed Windows is said not to be independent evidence, wherever the check runs.
/// </summary>
public class AuditCheckCommandTests
{
    private AuditFolderMaker _folder = null!;

    /// <summary>A new audit folder for the test to fill.</summary>
    [SetUp]
    public void MakeTheFolder() => _folder = new AuditFolderMaker();

    /// <summary>Takes the folder away.</summary>
    [TearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    /// <summary>An intact folder prints how many lines hold and each writer with its claim, and exits 0.</summary>
    [Test]
    public void AnIntactFolder_PrintsItsLinesAndWriters_AndExitsZero()
    {
        _folder.Claim("writer-a", OsFamily.Linux, "ext4").Call("writer-a", "op-1").Call("writer-a", "op-2")
            .Call("writer-b", "op-3");

        (int exit, string said) = Run(_folder.Audit);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0), said);
            Assert.That(said, Does.Contain("intact"));
            Assert.That(said, Does.Contain("Lines that hold: 4"));
            Assert.That(said, Does.Contain("writer-a: lines 3"));
            Assert.That(said, Does.Contain("ext4"));
            Assert.That(said, Does.Contain("writer-b: lines 1"));
        });
    }

    /// <summary>One line edited breaks the chain: the exit is 1 and the words name the file and the line.</summary>
    [Test]
    public void AFolderWithOneLineEdited_ExitsOne_AndNamesTheLine()
    {
        _folder.Claim("writer-a", OsFamily.Linux, "ext4").Call("writer-a", "op-1").Call("writer-a", "op-2")
            .Edit("op-2", "op-9");

        (int exit, string said) = Run(_folder.Audit);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1), said);
            Assert.That(said, Does.Contain("broken"));
            Assert.That(said, Does.Contain($"line 3 of {AuditFolderMaker.Month}"));
            Assert.That(said, Does.Contain("Lines that hold before it: 2"));
            Assert.That(said, Does.Contain("changed after it was written"));
            Assert.That(said, Does.Not.Contain("hashmismatch"));
        });
    }

    /// <summary>Each reason a line doesn't read has words of its own, so no verdict prints a name from code.</summary>
    [Test]
    public void EveryReasonALineDoesntRead_HasItsOwnWords()
    {
        var words = Enum.GetValues<EnvelopeProblem>().Select(AuditReport.WordsOf).ToList();

        Assert.That(words, Has.All.Not.Empty);
        Assert.That(words.Distinct().Count(), Is.EqualTo(words.Count));
    }

    /// <summary>A folder with no <c>format-4/</c> can't be checked: the exit is 2 and the words say what is missing.</summary>
    [Test]
    public void AFolderWithNoFormatFolder_ExitsTwo_AndSaysWhy()
    {
        Directory.Delete(_folder.Format);

        (int exit, string said) = Run(_folder.Audit);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2), said);
            Assert.That(said, Does.Contain("Can't check"));
            Assert.That(said, Does.Contain("format-4"));
            Assert.That(said, Does.Not.Contain("intact"));
        });
    }

    /// <summary>Without exactly one argument there is no folder to check: the exit is 2 and the words say what to give.</summary>
    [TestCase(0)]
    [TestCase(2)]
    public void WithoutOneFolder_ExitsTwo_AndSaysWhatToGive(int count)
    {
        string[] arguments = [.. Enumerable.Repeat(_folder.Audit, count)];

        (int exit, string said) = Run(arguments);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2), said);
            Assert.That(said, Does.Contain("one argument"));
        });
    }

    /// <summary>Every verdict on a chain says what it can't prove, an intact one and a broken one alike.</summary>
    [Test]
    public void EveryVerdict_PrintsWhatItCantProve()
    {
        _folder.Claim("writer-a", OsFamily.Linux, "ext4").Call("writer-a", "op-1");
        (_, string intact) = Run(_folder.Audit);
        _folder.Edit("op-1", "op-9");
        (_, string broken) = Run(_folder.Audit);

        Assert.Multiple(() =>
        {
            foreach (string said in new[] { intact, broken })
            {
                Assert.That(said, Does.Contain("can't prove"));
                Assert.That(said, Does.Contain("cut off the end"));
                Assert.That(said, Does.Contain("never proved"));
                Assert.That(said, Does.Contain("earlier format"));
            }
        });
    }

    /// <summary>Each thing a verdict can't prove has words, the retained head's too.</summary>
    [Test]
    public void EveryLimit_HasWords()
    {
        var words = Enum.GetValues<AuditLimit>().Select(AuditReport.WordsOf).ToList();

        Assert.That(words, Has.All.Not.Empty);
        Assert.That(words.Distinct().Count(), Is.EqualTo(words.Count));
    }

    /// <summary>
    /// A writer whose claim says Windows is said not to be independent evidence, whatever this check runs on, and
    /// another writer's claim of Linux is not.
    /// </summary>
    [Test]
    public void AWriterThatClaimedWindows_IsSaidNotToBeIndependentEvidence()
    {
        _folder.Claim("writer-win", OsFamily.Windows, "NTFS").Call("writer-win", "op-1")
            .Claim("writer-lin", OsFamily.Linux, "ext4").Call("writer-lin", "op-2");

        (int exit, string said) = Run(_folder.Audit);

        string[] notes = [.. said.Split('\n').Where(line => line.Contains("not independent evidence"))];
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0), said);
            Assert.That(notes, Has.Length.EqualTo(1), said);
            Assert.That(notes[0], Does.Contain("writer-win"));
        });
    }

    /// <summary>
    /// A writer that claimed Windows and kept its record in a database is not said to be independent evidence or not:
    /// its lines aren't on that machine's disk, so the sentence is only for a file store's writer.
    /// </summary>
    [Test]
    public void AWindowsWriterThatKeptItsRecordInADatabase_IsNotSaidToBeIndependentEvidence()
    {
        _folder.ClaimInDatabase("writer-db", OsFamily.Windows).Call("writer-db", "op-1");

        (int exit, string said) = Run(_folder.Audit);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0), said);
            Assert.That(said, Does.Not.Contain("not independent evidence"));
        });
    }

    /// <summary>Each writer is said with the store it claimed to keep its record in.</summary>
    [Test]
    public void EachWriter_IsSaidWithItsStore()
    {
        _folder.Claim("writer-file", OsFamily.Linux, "ext4").ClaimInDatabase("writer-db", OsFamily.Linux);

        (_, string said) = Run(_folder.Audit);

        string[] lines = said.Split('\n');
        Assert.Multiple(() =>
        {
            Assert.That(lines.Single(line => line.StartsWith("writer-file:", StringComparison.Ordinal)),
                Does.Contain("in the file store"));
            Assert.That(lines.Single(line => line.StartsWith("writer-db:", StringComparison.Ordinal)),
                Does.Contain("in the mongo store"));
        });
    }

    /// <summary>
    /// A writer whose store is a database is said to have had its lines acknowledged by the database and nothing
    /// more, with none of a file system's words.
    /// </summary>
    [Test]
    public void ADatabaseWriter_IsSaidAcknowledgedByTheDatabase_WithNoFileSystemWords()
    {
        _folder.ClaimInDatabase("writer-db", OsFamily.Linux);

        (_, string said) = Run(_folder.Audit);

        string line = said.Split('\n').Single(text => text.StartsWith("writer-db:", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(line, Does.Contain("acknowledged by the database"));
            Assert.That(line, Does.Not.Contain("file system"));
            Assert.That(line, Does.Not.Contain("persistent media"));
            Assert.That(line, Does.Not.Contain("names durable"));
        });
    }

    /// <summary>A torn last line doesn't break the chain: the exit is 0, and the words say where the end is torn.</summary>
    [Test]
    public void ATornEnd_IsSaid_ButDoesNotBreakTheChain()
    {
        _folder.Claim("writer-a", OsFamily.Linux, "ext4").Call("writer-a", "op-1").TearTheEnd();

        (int exit, string said) = Run(_folder.Audit);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0), said);
            Assert.That(said, Does.Contain($"torn line at line 3 of {AuditFolderMaker.Month}"));
        });
    }

    /// <summary>Runs the command and gives its exit code and everything it printed.</summary>
    private static (int Exit, string Said) Run(params string[] arguments)
    {
        var output = new StringWriter();
        int exit = AuditCheckCommand.Run(arguments, output);
        return (exit, output.ToString().ReplaceLineEndings("\n"));
    }
}
