using System.Text;
using System.Text.Json;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Tests.Audit.Sinks;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Audit.Arguments.AuditedCall;

namespace LouisAgent.Core.Tests.Agent.Audit.Arguments;

/// <summary>
/// Whatever a model sends, its line is written through the chain and reads back, and the sink stays ready; a line
/// whose arguments hold a shape no writer writes doesn't read.
/// </summary>
public class AuditArgumentsRoundTripTests
{
    /// <summary>Hostile values at the top level, as a model could send them.</summary>
    private static readonly object[] Hostile =
    [
        new object[] { "a null where text is marked", """{"branch":null}""" },
        new object[] { "a number where text is marked", """{"branch":42}""" },
        new object[] { "an object where text is marked", """{"branch":{"a":[1,2]}}""" },
        new object[] { "a lone surrogate, marked", """{"branch":"\uD800"}""" },
        new object[] { "a lone surrogate, unmarked", """{"text":"\uD800"}""" },
        new object[] { "an array 63 deep", $$"""{"payload":{{new string('[', 63)}}{{new string(']', 63)}}}""" }
    ];

    /// <summary>A hostile value's line is written through the chain and reads back, and the sink stays ready.</summary>
    [TestCaseSource(nameof(Hostile))]
    public async Task AHostileValue_IsWrittenAndReadBack(string what, string json)
    {
        var (line, sink) = await WrittenAndRead(From(json));

        Assert.Multiple(() =>
        {
            Assert.That(line.Arguments, Has.Count.EqualTo(1), what);
            Assert.That(() => sink.EnsureReady(), Throws.Nothing, what);
        });
    }

    /// <summary>A value with no bytes of its own reads back as an unreadable entry with the label's hash.</summary>
    [Test]
    public async Task AValueWithNoBytes_ReadsBack_AsTheLabelsHash([Values] bool aDelegate)
    {
        object payload = aDelegate ? new Action(() => { }) : default(JsonElement);

        var (line, _) = await WrittenAndRead(new AIFunctionArguments { ["payload"] = payload });

        Assert.That(line.Arguments.Single(), Is.EqualTo(new AuditArgument("payload", AuditValueKind.Unreadable,
            Hash: AuditHashKey.Process.Hash(NoBytesLabel))));
    }

    /// <summary>A line whose arguments hold a null, or an entry of a shape no writer writes, doesn't read.</summary>
    [TestCase("null", "a null entry")]
    [TestCase("""{"name":"force","kind":"boolean","value":"true","bytes":4}""", "a flag with a byte count")]
    [TestCase("""{"name":"text","kind":"text","hash":"not a hash"}""", "a hash that isn't one")]
    [TestCase("""{"name":"text","kind":"number","value":"3"}""", "a readable number")]
    [TestCase("""{"name":"","kind":"null"}""", "no name")]
    public async Task ALineWithAnArgumentOfNoKnownShape_DoesNotRead(string entry, string what)
    {
        var (line, _) = await WrittenAndRead(From("""{"branch":"main"}"""));
        string written = TextOf(line);
        string planted = written.Replace("""{"name":"branch","kind":"text","value":"main"}""", entry,
            StringComparison.Ordinal);

        bool read = AuditEventReader.TryRead(Encoding.UTF8.GetBytes(planted), out _, out string? reason);

        Assert.Multiple(() =>
        {
            Assert.That(planted, Is.Not.EqualTo(written), what);
            Assert.That(read, Is.False, what);
            Assert.That(reason, Is.Not.Empty, what);
        });
    }

    /// <summary>Writes the call's line through the chain over a store in memory, and reads the last one back.</summary>
    private static async Task<(AuditEvent.ToolCall Line, IAuditSink Sink)> WrittenAndRead(
        AIFunctionArguments arguments)
    {
        var store = new FakeAuditStore();
        var sink = new ChainedAuditSink(store);
        await CallAsync(arguments, sink, AuditHashKey.Process, Defaults);

        Assert.That(AuditEventReader.TryRead(store.Lines.Last().RecordBytes, out AuditEvent? read, out string? reason),
            Is.True, reason);
        return ((AuditEvent.ToolCall)read!, sink);
    }
}
