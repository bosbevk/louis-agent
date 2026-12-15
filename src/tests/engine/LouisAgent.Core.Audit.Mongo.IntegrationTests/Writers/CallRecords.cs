using System.Text;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using MongoDB.Bson;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers;

/// <summary>
/// The records the writers' tests write and read back: an effect's start and its end, each line of a database as its
/// writer, operation, stage and outcome, and a line placed by hand at a place, whatever it holds.
/// </summary>
internal static class CallRecords
{
    /// <summary>An effect's start, the same for every operation but its id.</summary>
    public static AuditEvent.ToolCall Start(string operation) => new(operation, "call-1", "GitPush",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Started,
        Outcome: null, "s-1", 1, "cli", AuditAttribution.Ungated, DateTimeOffset.UtcNow);

    /// <summary>The end of that operation's effect, which ran.</summary>
    public static AuditEvent.ToolCall End(string operation) => Start(operation) with
    {
        Stage = AuditStage.Ended,
        Outcome = AuditOutcome.Ran
    };

    /// <summary>
    /// Every line of the database as its writer, its operation or "claim", and a call's stage and outcome, in their
    /// places' order; a line or a record that doesn't read fails the test.
    /// </summary>
    public static async Task<List<(string, string, AuditStage?, AuditOutcome?)>> SummariesAsync(
        AuditDatabase database) =>
        [.. (await EventsAsync(database)).Select(Summary)];

    /// <summary>
    /// Every line of the database as the record it holds, in their places' order; a line or a record that doesn't
    /// read fails the test.
    /// </summary>
    public static async Task<List<AuditEvent>> EventsAsync(AuditDatabase database)
    {
        List<AuditEvent> events = [];
        foreach (BsonDocument document in await database.ReadLinesAsync())
        {
            byte[] bytes = Encoding.UTF8.GetBytes(document[Text].AsString);
            if (!AuditEnvelope.TryRead(bytes, out AuditLine? line, out EnvelopeProblem? problem))
                Assert.Fail($"line {document["_id"]} doesn't read: {problem}");
            if (!AuditEventReader.TryRead(line!.RecordBytes, out AuditEvent? record, out string? reason))
                Assert.Fail($"line {document["_id"]}'s record doesn't read: {reason}");
            events.Add(record!);
        }

        return events;
    }

    /// <summary>
    /// A line of the writer's at the place after the database's last, holding the text as it is: not a line at all,
    /// or a whole envelope around a record no build reads.
    /// </summary>
    public static async Task PlaceByHandAsync(AuditDatabase database, string writer, bool asAnEnvelope)
    {
        long place = (await database.ReadLinesAsync()).Count + 1;
        string text = asAnEnvelope
            ? Encoding.UTF8.GetString(AuditEnvelope.Write(new ChainTip(place - 1, ChainTip.Start.Hash),
                """{"kind":"other"}"""u8.ToArray()).Bytes)
            : "not a line";
        await database.Lines.InsertOneAsync(new BsonDocument { { "_id", place }, { Writer, writer }, { Text, text } });
    }

    /// <summary>A record as its writer, its operation or "claim", and a call's stage and outcome.</summary>
    private static (string, string, AuditStage?, AuditOutcome?) Summary(AuditEvent record) => record switch
    {
        AuditEvent.ToolCall call => (call.Writer, call.Operation, call.Stage, call.Outcome),
        _ => (record.Writer, "claim", null, null),
    };
}
