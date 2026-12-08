using LouisAgent.Core.Audit.Files;

namespace LouisAgent.Core.Tests.Audit.Files;

/// <summary>One writer at a time for a folder in this process, whichever sink, however its path is spelled.</summary>
public class AuditGateTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>A folder spelled with a trailing separator, or through a step back, is still the one folder.</summary>
    [Test]
    public void OneFolder_SpelledTwoWays_HasOneGate()
    {
        string folder = Folder();

        Assert.Multiple(() =>
        {
            Assert.That(AuditGate.For($"{folder}{Path.DirectorySeparatorChar}"), Is.SameAs(AuditGate.For(folder)));
            Assert.That(AuditGate.For(Path.Combine(folder, "inner", "..")), Is.SameAs(AuditGate.For(folder)));
            Assert.That(AuditGate.For(Folder()), Is.Not.SameAs(AuditGate.For(folder)));
        });
    }

    /// <summary>A second writer waits until the first has left.</summary>
    [Test]
    public async Task ASecondWriter_WaitsUntilTheFirstLeaves()
    {
        AuditGate gate = AuditGate.For(Folder());
        IDisposable first = await gate.EnterAsync(CancellationToken.None);

        Task<IDisposable> second = gate.EnterAsync(CancellationToken.None);
        bool waited = !second.IsCompleted;
        first.Dispose();
        using IDisposable entered = await second.WaitAsync(Patience);

        Assert.That(waited, Is.True);
    }

    /// <summary>Leaving twice lets one writer in, never two.</summary>
    [Test]
    public async Task LeavingTwice_LetsOneWriterIn()
    {
        AuditGate gate = AuditGate.For(Folder());
        IDisposable first = await gate.EnterAsync(CancellationToken.None);

        first.Dispose();
        first.Dispose();
        using IDisposable second = await gate.EnterAsync(CancellationToken.None).WaitAsync(Patience);
        Task<IDisposable> third = gate.EnterAsync(CancellationToken.None);

        Assert.That(third.IsCompleted, Is.False);
    }

    /// <summary>A folder of its own for each test, never made on the disk, since the gate only names it.</summary>
    private static string Folder() => Path.Combine(Path.GetTempPath(), $"audit-gate-{Guid.NewGuid():N}");
}
