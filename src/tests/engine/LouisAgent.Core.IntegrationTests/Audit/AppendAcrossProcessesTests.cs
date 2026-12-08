using System.Diagnostics;
using System.Text.Json;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;

namespace LouisAgent.Core.IntegrationTests.Audit;

/// <summary>
/// Two processes appending to one audit folder at once keep one chain: every record once, the sequence counting up
/// with no number twice, and each line naming the hash of the one before. The OS's lock is what keeps them apart.
/// </summary>
[Category("Integration")]
public class AppendAcrossProcessesTests
{
    private const int EachWrites = 300;

    /// <summary>Two writers, started together, leave one whole chain of both their records.</summary>
    [Test]
    public async Task TwoProcessesAppendingAtOnce_LeaveOneChain()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("audit-processes-");
        try
        {
            // Both wait for the go file, so they append together rather than one after the other.
            string go = Path.Combine(folder.FullName, "go");
            Process[] writers =
            [
                AuditWriterProcess.Start(folder.FullName, EachWrites, "writer-a", go),
                AuditWriterProcess.Start(folder.FullName, EachWrites, "writer-b", go),
            ];
            await File.WriteAllTextAsync(go, "");
            foreach (Process writer in writers) await AuditWriterProcess.FinishedAsync(writer);

            List<AuditLine> lines = Lines(folder.FullName);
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
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>Every line of every month's file, in order, each read strictly.</summary>
    private static List<AuditLine> Lines(string folder)
    {
        List<AuditLine> lines = [];
        foreach (string file in Directory.GetFiles(AuditFormat.FolderIn(folder), "audit-*.jsonl")
                     .Order(StringComparer.Ordinal))
        {
            byte[] bytes = File.ReadAllBytes(file);
            int start = 0;
            for (int end = Array.IndexOf(bytes, (byte)'\n'); end >= 0; end = Array.IndexOf(bytes, (byte)'\n', start))
            {
                if (!AuditEnvelope.TryRead(bytes.AsSpan(start..end), out AuditLine? line, out EnvelopeProblem? why))
                    Assert.Fail($"line {lines.Count + 1} doesn't read: {why}");
                lines.Add(line!);
                start = end + 1;
            }

            Assert.That(start, Is.EqualTo(bytes.Length), $"{file} ends in a torn line");
        }

        return lines;
    }

    /// <summary>The operation a line's record names.</summary>
    private static string Operation(AuditLine line)
    {
        using JsonDocument record = JsonDocument.Parse(line.Bytes.AsMemory(line.Record));
        return record.RootElement.GetProperty("operation").GetString()!;
    }

    /// <summary>The lines are one chain: sequence 1 upward, each naming the hash of the one before.</summary>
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
