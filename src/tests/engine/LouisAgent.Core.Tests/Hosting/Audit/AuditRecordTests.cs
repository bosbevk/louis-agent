using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Logging;

namespace LouisAgent.Core.Tests.Hosting.Audit;

/// <summary>
/// A host's audit record is the program's own sink, else the chained file under its log folder; either is recovered
/// before the host starts, and the start log says how durable the file is, fact by fact, never more than its folder
/// establishes.
/// </summary>
[NonParallelizable]
public class AuditRecordTests
{
    /// <summary>The host's limits at their defaults.</summary>
    private static readonly HostLimits Limits = new();

    private string _logs = null!;
    private string _workspace = null!;

    /// <summary>A logs folder of the test's own, and an agent's workspace apart from it.</summary>
    [SetUp]
    public void MakeTheLogsFolder()
    {
        _logs = Directory.CreateTempSubdirectory("audit-record-").FullName;
        _workspace = Directory.CreateTempSubdirectory("audit-record-workspace-").FullName;
    }

    /// <summary>Takes the folders away, and puts the logging back.</summary>
    [TearDown]
    public void TearDown()
    {
        AgentLogging.Configure(null);
        Directory.Delete(_logs, recursive: true);
        Directory.Delete(_workspace, recursive: true);
    }

    /// <summary>The program's own sink is the record, its open calls are recovered, and the log says so.</summary>
    [Test]
    public void AProgramsOwnSink_IsTheRecord_AndItsOpenCallsAreRecovered()
    {
        var own = new RecoveringSink(2);
        IAuditSink? record = null;

        string log = StderrOf(() => record = AuditRecord.Open(new AgentOptions(), Limits,
            new HostServices(Audit: own)));

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.SameAs(own));
            Assert.That(own.Recovered, Is.True);
            Assert.That(log, Does.Contain("Audit record: the program's own RecoveringSink"));
            Assert.That(log, Does.Contain("now read as unknown: 2"));
        });
    }

    /// <summary>A recovery that ended no call says nothing about it.</summary>
    [Test]
    public void ARecoveryThatEndedNoCall_IsNotLogged()
    {
        string log = StderrOf(() => AuditRecord.Open(new AgentOptions(), Limits,
            new HostServices(Audit: new RecoveringSink(0))));

        Assert.That(log, Does.Not.Contain("read as unknown"));
    }

    /// <summary>
    /// The start log names the key an operator's values hash under, where it came from, and the process key a
    /// visitor's hash under, with a sink of the program's own too, and never the key itself.
    /// </summary>
    [Test]
    public void TheStartLog_NamesBothKeysIds_AndNeverAKey()
    {
        string key = Convert.ToBase64String(Enumerable.Range(0, 32).Select(at => (byte)(at * 5)).ToArray());
        var options = new AgentOptions { AuditHashKey = key };

        string log = StderrOf(() => AuditRecord.Open(options, Limits,
            new HostServices(Audit: new RecoveringSink(0))));

        Assert.Multiple(() =>
        {
            Assert.That(log, Does.Contain(
                $"under key {AuditHashKey.Of(options).Id} (configured), a visitor's under this process's key {AuditHashKey.Process.Id}"));
            Assert.That(log, Does.Not.Contain(key[..8]));
        });
    }

    /// <summary>With no key set, an operator's values hash under the process key too, and the log says so.</summary>
    [Test]
    public void WithNoKey_TheStartLog_NamesTheProcessKeyForBoth() =>
        Assert.That(StderrOf(() => AuditRecord.Open(new AgentOptions(), Limits,
                new HostServices(Audit: new RecoveringSink(0)))),
            Does.Contain($"under key {AuditHashKey.Process.Id} (made for this process)"));

    /// <summary>
    /// With no sink of the program's own, the record is the chained file in audit/ under the log folder.
    /// </summary>
    [Test]
    public void WithALogFolder_TheRecordIsTheChainedFileUnderIt()
    {
        var agent = new AgentOptions
        {
            LogDirectory = _logs,
            WorkspaceRoot = _workspace
        };
        IAuditSink? record = null;

        string log = StderrOf(() => record = AuditRecord.Open(agent, Limits, HostServices.None));

        string folder = Path.Combine(_logs, AuditRecord.Folder);
        Assert.Multiple(() =>
        {
            Assert.That(record, Is.TypeOf<ChainedAuditSink>());
            Assert.That(Directory.Exists(folder), Is.True);
            Assert.That(log, Does.Contain($"Audit record: {folder}").And.Not.Contain(AuditFormat.Folder));
        });
    }

    /// <summary>
    /// The record's folder is the one named for it, else audit/ under the log folder, else there is none.
    /// </summary>
    [Test]
    public void TheFolder_IsTheOneNamed_ElseTheLogFoldersAudit()
    {
        var named = new AgentOptions
        {
            LogDirectory = "logs",
            AuditDirectory = "/audit"
        };
        var logsOnly = new AgentOptions { LogDirectory = "logs" };

        Assert.Multiple(() =>
        {
            Assert.That(AuditRecord.FolderOf(named), Is.EqualTo("/audit"));
            Assert.That(AuditRecord.FolderOf(logsOnly), Is.EqualTo(Path.Combine("logs", AuditRecord.Folder)));
            Assert.That(AuditRecord.FolderOf(new AgentOptions()), Is.Null);
        });
    }

    /// <summary>A folder named for the record holds it, and nothing is made under the log folder.</summary>
    [Test]
    public void WithAnAuditFolderNamed_TheRecordIsThere_NotUnderTheLogs()
    {
        string named = Path.Combine(_logs, "elsewhere");
        var agent = new AgentOptions
        {
            LogDirectory = _logs,
            AuditDirectory = named,
            WorkspaceRoot = _workspace
        };

        string log = StderrOf(() => AuditRecord.Open(agent, Limits, HostServices.None));

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(named), Is.True);
            Assert.That(Directory.Exists(Path.Combine(_logs, AuditRecord.Folder)), Is.False);
            Assert.That(log, Does.Contain($"Audit record: {named}"));
        });
    }

    /// <summary>
    /// A record copied in from elsewhere names a writer whose lock file isn't there, so recovery can't tell whether
    /// it lives: the host doesn't start, the refusal names the file, and the record is left as it was.
    /// </summary>
    [Test]
    public void ARecoveryThatCantDecide_StopsTheHost_AndWritesNothing()
    {
        string format = Directory.CreateDirectory(AuditFormat.FolderIn(Path.Combine(_logs, AuditRecord.Folder)))
            .FullName;
        string month = Path.Combine(format, "audit-2026-11.jsonl");
        AuditLine copied = AuditEnvelope.Write(ChainTip.Start, AuditJson.BytesOf(OpenStartOf("vanished")));
        File.WriteAllBytes(month, [.. copied.Bytes, (byte)'\n']);
        byte[] before = File.ReadAllBytes(month);
        var agent = new AgentOptions
        {
            LogDirectory = _logs,
            WorkspaceRoot = _workspace
        };

        AuditUnavailableException? refused = null;
        StderrOf(() =>
            refused = Assert.Catch<AuditUnavailableException>(() => AuditRecord.Open(agent, Limits, HostServices.None)));

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain(WriterLock.FileName("vanished")));
            Assert.That(File.ReadAllBytes(month), Is.EqualTo(before));
        });
    }

    /// <summary>
    /// With neither a log folder nor a sink of the program's own there is nowhere to record a call, so the host
    /// doesn't start, and says which setting names the folder.
    /// </summary>
    [Test]
    public void WithNeitherAFolderNorASink_TheHostDoesntStart_NamingTheSetting() =>
        Assert.That(() => AuditRecord.Open(new AgentOptions(), Limits, HostServices.None),
            Throws.InvalidOperationException.With.Message.Contains("Agent:LogDirectory"));

    /// <summary>The full guarantee is said whole, and nothing is warned of.</summary>
    [Test]
    public void TheFullGuarantee_IsSaidWhole_WithNoWarning()
    {
        string log = StderrOf(() => AuditRecord.Say("logs/audit", AuditGuarantee.Full));

        Assert.Multiple(() =>
        {
            Assert.That(log, Does.Contain(
                """
                Audit record: logs/audit; each record and each new file's name is synced in this folder, durable as far as the storage beneath honours the flushes
                """));
            Assert.That(log, Does.Not.Contain("[WARN]"));
        });
    }

    /// <summary>
    /// A guarantee short of the full one is said fact by fact, each fact this OS doesn't establish a warning of its
    /// own, and never in the full one's words.
    /// </summary>
    [Test]
    public void AnAcknowledgedGuarantee_IsSaidFactByFact_NeverAsTheFullOne()
    {
        string log = StderrOf(() => AuditRecord.Say("logs/audit", AuditGuarantee.Acknowledged));

        Assert.Multiple(() =>
        {
            Assert.That(log, Does.Contain("Audit record: logs/audit"));
            Assert.That(log, Does.Not.Contain("documented to reach"));
            Assert.That(log, Does.Contain("[WARN] Audit record: a flushed write isn't established to reach"));
            Assert.That(log, Does.Contain("[WARN] Audit record: a new file's name isn't established"));
            Assert.That(log, Does.Not.Contain("doesn't acknowledge"));
        });
    }

    /// <summary>What the host's start logs on stderr while the work runs.</summary>
    private static string StderrOf(Action work)
    {
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        try
        {
            AgentLogging.Configure(null);
            work();
        }
        finally
        {
            Console.SetError(original);
        }

        return stderr.ToString();
    }

    /// <summary>An effect's start that a writer wrote and never ended.</summary>
    private static AuditEvent.ToolCall OpenStartOf(string writer) => new("op-1", "call-1", "GitPush",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Started,
        Outcome: null, "s-1", 1, "cli", AuditAttribution.Ungated,
        new DateTimeOffset(2026, 11, 30, 11, 0, 0, TimeSpan.Zero))
    { Writer = writer };

    /// <summary>A program's own sink, whose recovery ends as many open calls as it was given.</summary>
    private sealed class RecoveringSink(int ends) : IAuditSink
    {
        /// <summary>Whether the host asked it to recover.</summary>
        public bool Recovered { get; private set; }

        /// <summary>Always takes calls.</summary>
        public void EnsureReady()
        {
        }

        /// <summary>Ends its open calls, as many as it was given.</summary>
        public Task<int> OpenAsync(CancellationToken cancellationToken)
        {
            Recovered = true;
            return Task.FromResult(ends);
        }

        /// <summary>Keeps nothing.</summary>
        public Task WriteAsync(AuditEvent record, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
