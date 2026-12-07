using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Integrity;

/// <summary>
/// What wraps each record in the audit file: its format's version, its place in the chain, the hash of the line
/// before it, and its own hash. A line is written once, and read back from its exact bytes.
/// </summary>
/// <param name="Version">The envelope's format version.</param>
/// <param name="Sequence">The line's place in the chain, counted from 1.</param>
/// <param name="Previous">The hash of the line before it, or zeros for the first.</param>
/// <param name="Hash">The hash of this line's bytes, from its first brace to the end of its record.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records, by hand only for bytes</seealso>
public sealed record AuditEnvelope(int Version, long Sequence, string Previous, string Hash)
{
    /// <summary>The envelope's format version this code writes and reads.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The envelope's fields, in the one order a line holds them.</summary>
    internal static readonly string[] Fields = ["v", "seq", "prev", "record", "hash"];

    /// <summary>The next line of a chain that ends at <paramref name="after"/>, holding this record.</summary>
    public static AuditLine Write(ChainTip after, AuditEvent record)
    {
        byte[] recordBytes = JsonSerializer.SerializeToUtf8Bytes(record, AuditJson.Options);
        var buffer = new ArrayBufferWriter<byte>();
        using var json = new Utf8JsonWriter(buffer);

        // Everything up to the end of the record is what the hash covers, so it is written and flushed first.
        json.WriteStartObject();
        json.WriteNumber(Fields[0], CurrentVersion);
        json.WriteNumber(Fields[1], after.NextSequence);
        json.WriteString(Fields[2], after.Hash);
        json.WritePropertyName(Fields[3]);
        json.Flush();
        int recordStart = buffer.WrittenCount;
        json.WriteRawValue(recordBytes);
        json.Flush();
        int recordEnd = buffer.WrittenCount;
        string hash = ChainHash.Of(buffer.WrittenSpan);

        json.WriteString(Fields[4], hash);
        json.WriteEndObject();
        json.Flush();

        var envelope = new AuditEnvelope(CurrentVersion, after.NextSequence, after.Hash, hash);
        return new AuditLine(envelope, buffer.WrittenSpan.ToArray(), recordStart..recordEnd);
    }

    /// <summary>Reads a line back from its exact bytes, or says why it isn't a whole, untouched envelope.</summary>
    public static bool TryRead(ReadOnlySpan<byte> line, [NotNullWhen(true)] out AuditLine? read,
        out EnvelopeProblem? problem)
    {
        try
        {
            problem = EnvelopeReader.Read(line, out read);
        }
        catch (JsonException)
        {
            read = null;
            problem = EnvelopeProblem.NotJson;
        }

        return problem is null && read is not null;
    }
}
