using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing.Audit;

namespace LouisAgent.Core.Tests.Audit.Files.Contract;

/// <summary>
/// The file store keeps every store's promise as it appends and opens, in a folder of its own for each test, with the
/// OS's own locks but for the writers the test keeps alive: in one process the OS's lock can't stand for another's.
/// </summary>
public class AuditFileStoreContractTests : AuditStoreContract
{
    /// <summary>The OS's own locks, but for the writers the test keeps alive.</summary>
    private readonly HeldLocks _locks = new();

    /// <summary>The test's logs folder.</summary>
    private string _logs = "";

    /// <summary>The test's audit folder, inside its logs folder.</summary>
    private string Folder => Path.Combine(_logs, "audit");

    /// <summary>A logs folder of the test's own.</summary>
    [SetUp]
    public void MakeTheLogsFolder() => _logs = Directory.CreateTempSubdirectory("audit-contract-").FullName;

    /// <summary>Takes the logs folder away again.</summary>
    [TearDown]
    public void RemoveTheLogsFolder() => Directory.Delete(_logs, recursive: true);

    /// <inheritdoc />
    protected override IAuditStore OpenStore() => AuditFileStore.Create(Folder, _locks,
        new RecordingFolderSync(), TimeProvider.System, new HostLimits());

    /// <summary>The writer's lock file, left in the format's folder for no process to hold.</summary>
    protected override Task MakeGoneAsync(string writer) =>
        File.WriteAllBytesAsync(Path.Combine(AuditFormat.FolderIn(Folder), WriterLock.FileName(writer)), []);

    /// <summary>The writer's lock file, held by another process as far as the store can tell.</summary>
    protected override async Task KeepAliveAsync(string writer)
    {
        await MakeGoneAsync(writer);
        _locks.HeldElsewhere.Add(WriterLock.FileName(writer));
    }

    /// <summary>No lock file for the writer at all, so the store has nothing to look at.</summary>
    protected override Task MakeUntellableAsync(string writer) => Task.CompletedTask;

    /// <inheritdoc />
    protected override Task<IReadOnlyList<byte[]>> ReadLinesAsync()
    {
        string format = AuditFormat.FolderIn(Folder);
        IReadOnlyList<byte[]> lines = Directory.Exists(format)
            ? AuditSegments.All(format).SelectMany(segment => LinesOf(File.ReadAllBytes(segment))).ToList()
            : [];
        return Task.FromResult(lines);
    }

    /// <inheritdoc />
    protected override Task<IDisposable> TakeTheTurnAsync() =>
        AuditGate.For(AuditFormat.FolderIn(Folder)).EnterAsync(CancellationToken.None);

    /// <summary>A segment's whole lines, each without the newline that ends it.</summary>
    private static IEnumerable<byte[]> LinesOf(byte[] segment)
    {
        int start = 0;
        for (int end = Array.IndexOf(segment, (byte)'\n'); end >= 0; end = Array.IndexOf(segment, (byte)'\n', start))
        {
            yield return segment[start..end];
            start = end + 1;
        }
    }
}
