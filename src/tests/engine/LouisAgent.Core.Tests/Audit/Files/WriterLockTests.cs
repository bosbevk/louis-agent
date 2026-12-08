using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Tests.Audit.Files;

/// <summary>
/// A process is one writer per audit folder: one id, however the folder is spelled, and its lock file in the folder.
/// Whether another process sees the lock held is the integration tests'; a test here never opens the lock file
/// again, since on Linux closing any handle to it lets the process's lock go.
/// </summary>
public class WriterLockTests
{
    private string _folder = "";

    /// <summary>A folder of its own for the writer's lock file.</summary>
    [SetUp]
    public void MakeTheFolder() => _folder = Directory.CreateTempSubdirectory("writer-lock-").FullName;

    /// <summary>Takes the folder away again.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>One folder has one writer in a process, however its path is spelled.</summary>
    [Test]
    public void OneFolder_HasOneWriter_HoweverItsPathIsSpelled()
    {
        WriterLock first = WriterLock.For(_folder, new OsFileLock());
        WriterLock second = WriterLock.For(Path.Combine(_folder, "..", Path.GetFileName(_folder)) + "/",
            new OsFileLock());

        Assert.That(second, Is.SameAs(first));
    }

    /// <summary>Another folder has a writer of its own.</summary>
    [Test]
    public void AnotherFolder_HasAWriterOfItsOwn()
    {
        string other = Path.Combine(_folder, "other");
        Directory.CreateDirectory(other);

        Assert.That(WriterLock.For(other, new OsFileLock()).Id,
            Is.Not.EqualTo(WriterLock.For(_folder, new OsFileLock()).Id));
    }

    /// <summary>The writer's lock file is in the folder, named for its id.</summary>
    [Test]
    public void TheWritersLockFile_IsInTheFolder_NamedForItsId()
    {
        WriterLock writer = WriterLock.For(_folder, new OsFileLock());

        Assert.That(Path.Combine(_folder, WriterLock.FileName(writer.Id)), Does.Exist);
    }
}
