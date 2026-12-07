using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Tests.Audit.Platform;

/// <summary>
/// The OS's lock within this process: it makes its file, is taken again once let go, and a wait for it can be
/// cancelled. Two processes kept apart by it are the integration tests'.
/// </summary>
public class OsFileLockTests
{
    private string _folder = "";

    /// <summary>A folder of its own for the lock file.</summary>
    [SetUp]
    public void MakeTheFolder() => _folder = Directory.CreateTempSubdirectory("file-lock-").FullName;

    /// <summary>Takes the folder away again.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>The lock makes its file, and once let go is taken again.</summary>
    [Test]
    public async Task ALockLetGo_IsTakenAgain()
    {
        string path = Path.Combine(_folder, "append.lock");
        var locks = new OsFileLock();

        IDisposable? first = locks.TryTake(path);
        bool made = File.Exists(path);
        first?.Dispose();
        IDisposable? second = locks.TryTake(path);
        second?.Dispose();
        using IDisposable third =
            await locks.TakeAsync(path, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Null);
            Assert.That(made, Is.True);
            Assert.That(second, Is.Not.Null);
        });
    }

    /// <summary>
    /// A lock file that must be there is taken when it is, and when it isn't, the take is refused and no file is
    /// made, so a writer's lock file is never made by someone asking whether that writer lives.
    /// </summary>
    [Test]
    public void ALockFileThatMustBeThere_IsNeverMade()
    {
        string there = Path.Combine(_folder, "writer-a.lock");
        string missing = Path.Combine(_folder, "writer-b.lock");
        File.WriteAllBytes(there, []);
        var locks = new OsFileLock();

        IDisposable? taken = locks.TryTakeExisting(there);
        taken?.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(taken, Is.Not.Null);
            Assert.That(() => locks.TryTakeExisting(missing), Throws.InstanceOf<FileNotFoundException>());
            Assert.That(missing, Does.Not.Exist);
        });
    }

    /// <summary>A wait already cancelled is given up at once, whether or not the lock is free.</summary>
    [Test]
    public void AWaitCancelled_IsGivenUp()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.CatchAsync<OperationCanceledException>(() =>
            new OsFileLock().TakeAsync(Path.Combine(_folder, "append.lock"), cancel.Token));
    }
}
