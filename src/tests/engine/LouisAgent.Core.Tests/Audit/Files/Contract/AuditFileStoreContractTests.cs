using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing.Audit;

namespace LouisAgent.Core.Tests.Audit.Files.Contract;

/// <summary>
/// The file store keeps every store's promise as it appends, in a folder of its own for each test, with the OS's own
/// locks.
/// </summary>
public class AuditFileStoreContractTests : AuditStoreContract
{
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
    protected override IAuditStore OpenStore() => AuditFileStore.Create(Folder, new OsFileLock(),
        new RecordingFolderSync(), TimeProvider.System, new HostLimits());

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
