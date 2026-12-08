using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Arguments;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Audit.Arguments.AuditedCall;

namespace LouisAgent.Core.Tests.Agent.Audit.Arguments.Drafts;

/// <summary>
/// A draft record's marked fields on a call's line: read as the tool's binder reads the draft, so what the line
/// keeps is what the method received, beside the whole draft's hash; a draft the binder can't read is hashed whole.
/// </summary>
public class DraftFieldsTests
{
    private static readonly AuditHashKey Key = AuditHashKey.Process;

    /// <summary>A draft's marked fields are kept as <c>draft.name</c>, after the whole draft's hash.</summary>
    [Test]
    public async Task ADraftsMarkedFields_AreKept_AfterItsHash()
    {
        var (line, _) = await SaveAsync("""{"draft":{"skillFile":"notes/SKILL.md","toolset":"files","body":"x"}}""");

        Assert.Multiple(() =>
        {
            Assert.That(line.Arguments.Select(argument => argument.Name),
                Is.EqualTo(new[] { "draft", "draft.skillFile", "draft.toolset" }));
            Assert.That(line.Arguments[0].Kind, Is.EqualTo(AuditValueKind.Object));
            Assert.That(line.Arguments[0].Hash, Is.Not.Null);
            Assert.That(line.Arguments[1], Is.EqualTo(Kept("draft.skillFile", "notes/SKILL.md")));
            Assert.That(TextOf(line), Does.Not.Contain("\"x\""));
        });
    }

    /// <summary>
    /// A field sent twice, in other capitals or alone in the wrong capitals, records what the method received, never
    /// a decoy beside it.
    /// </summary>
    [TestCase("""{"draft":{"skillFile":"a","SKILLFILE":"b","body":""}}""")]
    [TestCase("""{"draft":{"skillFile":"a","skillFile":"b","body":""}}""")]
    [TestCase("""{"draft":{"SKILLFILE":"b","body":""}}""")]
    public async Task ADecoyField_RecordsWhatTheMethodReceived(string sent)
    {
        var (line, received) = await SaveAsync(sent);

        var field = line.Arguments.SingleOrDefault(argument => argument.Name == "draft.skillFile");
        Assert.That(field?.Value, Is.EqualTo(received?.SkillFile));
    }

    /// <summary>A draft sent as a JSON string is hashed whole, and the line is written.</summary>
    [Test]
    public async Task ADraftSentAsAString_IsHashedWhole()
    {
        var (line, _) = await SaveAsync("""{"draft":"{\"skillFile\":\"a\",\"body\":\"\"}"}""");

        Assert.Multiple(() =>
        {
            Assert.That(line.Arguments.Single().Name, Is.EqualTo("draft"));
            Assert.That(line.Arguments.Single().Value, Is.Null);
        });
    }

    /// <summary>
    /// A null and a wrong type in a marked field, and a long array where a text is declared, are written whole, and
    /// the sink is still ready.
    /// </summary>
    [TestCase("""{"draft":{"skillFile":null,"body":""}}""", true)]
    [TestCase("""{"draft":{"skillFile":42,"body":""}}""", false)]
    [TestCase(LongArray, false)]
    public async Task AnOddField_IsWritten_AndTheSinkStaysReady(string sent, bool read)
    {
        string numbers = string.Join(',', Enumerable.Repeat("1", 10_000));
        if (sent == LongArray)
            sent = $$$"""{"draft":{"skillFile":[{{{numbers}}}],"body":""}}""";

        var (line, _) = await SaveAsync(sent);

        // A draft the binder read keeps each marked field as the method received it, a missing one as a null.
        Assert.That(line.Arguments.Select(argument => argument.Name),
            Is.EqualTo(read ? new[] { "draft", "draft.skillFile", "draft.toolset" } : new[] { "draft" }));
    }

    /// <summary>
    /// A draft whose marked field throws when it is read keeps only its whole hash, and the call is still recorded.
    /// </summary>
    [Test]
    public async Task ADraftWhoseFieldThrows_IsHashedWhole_AndItsCallRecorded()
    {
        var sink = new RecordingAuditSink();
        var function = AgentCatalog.FunctionOf(typeof(TitleTools).GetMethod(nameof(TitleTools.Keep))!,
            _ => new TitleTools());
        var audited = (AIFunction)AuditedTool.Around(function, sink, Key, Defaults, TimeProvider.System);

        await audited.InvokeAsync(From("""{"draft":{"body":"x"}}"""));

        Assert.That(sink.Records.OfType<AuditEvent.ToolCall>().Select(line => line.Arguments.Single().Name),
            Is.Not.Empty.And.All.EqualTo("draft"));
    }

    /// <summary>Stands in for a draft whose marked text is sent as an array of ten thousand numbers.</summary>
    private const string LongArray = "a long array";

    /// <summary>A marked text kept whole.</summary>
    private static AuditArgument Kept(string name, string value) => new(name, AuditValueKind.Text, Value: value);

    /// <summary>Calls the planted save through the audit; gives its line and the draft the method received.</summary>
    private static async Task<(AuditEvent.ToolCall Line, SkillDraft? Received)> SaveAsync(string json)
    {
        var tools = new DraftTools();
        var sink = new RecordingAuditSink();
        var function = AgentCatalog.FunctionOf(typeof(DraftTools).GetMethod(nameof(DraftTools.Save))!, _ => tools);
        var audited = (AIFunction)AuditedTool.Around(function, sink, Key, Defaults, TimeProvider.System);
        try
        {
            await audited.InvokeAsync(From(json));
        }
        catch (Exception)
        {
            // The binder may refuse what was sent; the line is written either way.
        }

        sink.EnsureReady();
        return (sink.Records.Last(), tools.Received);
    }

    /// <summary>A skill's draft, its file and toolset marked readable, its body not.</summary>
    public sealed record SkillDraft(
        [property: ReadableInAudit] string? SkillFile,
        [property: ReadableInAudit] string? Toolset,
        string Body);

    /// <summary>A draft whose marked title is worked out, and fails whenever it is read.</summary>
    public sealed record TitledDraft(string Body)
    {
        /// <summary>A title that can't be read.</summary>
        [ReadableInAudit]
        public string Title => throw new InvalidOperationException("The title can't be read.");
    }

    /// <summary>A tool that keeps a titled draft.</summary>
    public sealed class TitleTools
    {
        /// <summary>Keeps a draft.</summary>
        [ToolEffect(ReadOnly = true, OpenWorld = false)]
        public string Keep(TitledDraft draft) => draft.Body;
    }

    /// <summary>A tool that saves a draft, and keeps the one it received.</summary>
    public sealed class DraftTools
    {
        /// <summary>The draft the method received, if the binder read one.</summary>
        internal SkillDraft? Received;

        /// <summary>Saves a skill's draft.</summary>
        [ToolEffect(ReadOnly = true, OpenWorld = false)]
        public string Save(SkillDraft draft)
        {
            Received = draft;
            return "saved";
        }
    }
}
