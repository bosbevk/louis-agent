using System.Diagnostics;
using System.Text;
using System.Text.Json;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using MongoDB.Bson;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Processes;

/// <summary>
/// Two processes appending to one collection at once keep one chain, on MongoDB and on DocumentDB, each where its
/// variable names a server: every record once, the places counting up from one with none twice, and each line naming
/// the hash of the one before. The unique place is all that keeps them apart.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class AppendAcrossProcessesTests(string setting)
{
    /// <summary>How many records each writer appends.</summary>
    private const int EachWrites = 200;

    private AuditDatabase? _database;
    private DirectoryInfo? _folder;

    /// <summary>A database of the test's own, set up, and a folder for the go file.</summary>
    [SetUp]
    public async Task SetUpTheDatabase()
    {
        _database = await AuditDatabase.SetUpAsync(setting);
        _folder = Directory.CreateTempSubdirectory("audit-mongo-processes-");
    }

    /// <summary>Drops the test's database, and deletes its folder.</summary>
    [TearDown]
    public async Task DropTheDatabase()
    {
        if (_database is not null) await _database.DropAsync();
        _folder?.Delete(recursive: true);
    }

    /// <summary>Two writers, started together on one collection, leave one whole chain of both their records.</summary>
    [Test]
    public async Task TwoProcessesAppendingAtOnce_LeaveOneChain()
    {
        // Both wait for the go file, so they append together rather than one after the other.
        string go = Path.Combine(_folder!.FullName, "go");
        Process[] writers =
        [
            MongoWriterProcess.Start(setting, _database!.Url, EachWrites, "writer-a", go),
            MongoWriterProcess.Start(setting, _database.Url, EachWrites, "writer-b", go),
        ];
        await File.WriteAllTextAsync(go, "");
        foreach (Process writer in writers) await MongoWriterProcess.FinishedAsync(writer);

        List<AuditLine> lines = await LinesAsync();
        List<string> operations = lines.Select(Operation).Order(StringComparer.Ordinal).ToList();
        List<string> expected = ((string[])["writer-a", "writer-b"])
            .SelectMany(writer => Enumerable.Range(1, EachWrites).Select(number => $"{writer}-{number}"))
            .Order(StringComparer.Ordinal).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(operations, Is.EqualTo(expected));
            AssertOneChain(lines);
        });
    }

    /// <summary>Every line in the collection, in their places' order, each read strictly.</summary>
    private async Task<List<AuditLine>> LinesAsync()
    {
        List<AuditLine> lines = [];
        foreach (BsonDocument document in await _database!.ReadLinesAsync())
        {
            byte[] bytes = Encoding.UTF8.GetBytes(document[Text].AsString);
            if (!AuditEnvelope.TryRead(bytes, out AuditLine? line, out EnvelopeProblem? why))
                Assert.Fail($"line {document["_id"]} doesn't read: {why}");
            lines.Add(line!);
        }

        return lines;
    }

    /// <summary>The operation a line's record names.</summary>
    private static string Operation(AuditLine line)
    {
        using JsonDocument record = JsonDocument.Parse(line.Bytes.AsMemory(line.Record));
        return record.RootElement.GetProperty("operation").GetString()!;
    }

    /// <summary>The lines are one chain: place 1 upward, each naming the hash of the one before.</summary>
    private static void AssertOneChain(List<AuditLine> lines)
    {
        ChainTip tip = ChainTip.Start;
        foreach (AuditLine line in lines)
        {
            Assert.That(line.Envelope.Previous, Is.EqualTo(tip.Hash), $"line {tip.NextSequence}");
            Assert.That(line.Envelope.Sequence, Is.EqualTo(tip.NextSequence));
            tip = line.Tip;
        }
    }
}
