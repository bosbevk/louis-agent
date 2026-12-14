using System.Text;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting.Audit;

/// <summary>
/// The check a person would make by hand, end to end on a real folder: a host's record opened under its log folder,
/// a read and an effect run through an engine, the verifier finding one whole chain, and one line edited afterwards
/// named where it was changed.
/// </summary>
[NonParallelizable]
public class AuditRecordVerifiedTests
{
    private string _logs = null!;
    private string _workspace = null!;

    /// <summary>A logs folder of the test's own, and an agent's workspace apart from it.</summary>
    [SetUp]
    public void MakeTheLogsFolder()
    {
        _logs = Directory.CreateTempSubdirectory("audit-verified-").FullName;
        _workspace = Directory.CreateTempSubdirectory("audit-verified-workspace-").FullName;
    }

    /// <summary>Takes the folders away.</summary>
    [TearDown]
    public void RemoveTheLogsFolder()
    {
        Directory.Delete(_logs, recursive: true);
        Directory.Delete(_workspace, recursive: true);
    }

    /// <summary>A read and a note the engine can call.</summary>
    private sealed class NoteTools
    {
        /// <summary>Reads the note.</summary>
        [System.ComponentModel.Description("Reads the note")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string ReadNote() => "the note";

        /// <summary>Writes a note.</summary>
        [System.ComponentModel.Description("Writes a note")]
        [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
        public string WriteNote() => "written";
    }

    /// <summary>
    /// A record opened and then a turn that reads and writes leave four lines, the writer's claim, the read's end and
    /// the effect's start and end, as one intact chain; the start changed afterwards is named at its line, by its
    /// own hash.
    /// </summary>
    [Test]
    public async Task ATurnsRecord_IsIntact_UntilALineIsEdited()
    {
        var agent = new AgentOptions
        {
            LogDirectory = _logs,
            WorkspaceRoot = _workspace
        };
        IAuditSink record = AuditRecord.Open(agent, new HostLimits(), HostServices.None);
        string folder = Path.Combine(_logs, AuditRecord.Folder);

        await TurnAsync(Engine(record));
        AuditVerdict written = AuditVerifier.Verify(folder);

        // Edit the effect's start in place, as someone covering a call would, leaving its hash as it was.
        string[] months = Directory.GetFiles(AuditFormat.FolderIn(folder), "*.jsonl");
        Assert.That(months, Is.Not.Empty, "the turn's lines are in the format's folder");
        Assume.That(months, Has.Length.EqualTo(1), "the turn crossed a month's end, so its lines are in two files");
        string month = months[0];
        string[] lines = File.ReadAllLines(month);
        lines[2] = lines[2].Replace("WriteNote", "ReadNote", StringComparison.Ordinal);
        // Written back as the record writes, UTF-8 with no byte-order mark and a newline after every line.
        File.WriteAllText(month, $"{string.Join('\n', lines)}\n", new UTF8Encoding(false));
        AuditVerdict edited = AuditVerifier.Verify(folder);

        var atTheEdit = new ChainBreak(Path.GetFileName(month), 3, 3, ChainProblem.LineUnreadable,
            EnvelopeProblem.HashMismatch);
        Assert.Multiple(() =>
        {
            Assert.That((written.Lines, written.IsIntact), Is.EqualTo((4L, true)));
            Assert.That(edited.Break, Is.EqualTo(atTheEdit));
        });
    }

    /// <summary>
    /// An engine over the note tools, with a model that reads, then writes, then answers, and this record.
    /// </summary>
    private static AgentEngine Engine(IAuditSink record)
    {
        var model = new FakeChatClient(_ => Calls("call_1", "ReadNote"), _ => Calls("call_2", "WriteNote"),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")));
        return AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), model, TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([new NoteTools()])
            .WithAudit(record).Build();
    }

    /// <summary>The model's call to one tool.</summary>
    private static ChatResponse Calls(string id, string tool) =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(id, tool)]));

    /// <summary>One streamed turn.</summary>
    private static async Task TurnAsync(AgentEngine engine)
    {
        var history = engine.StartConversation();
        using (UsageScope.Begin(host: "test", session: "s1", turn: 1))
            await foreach (var _ in engine.StreamPromptAsync(history, "read the note, then write one"))
            {
            }
    }
}
