using System.Text;
using System.Text.Json;

namespace LouisAgent.Core.Audit.Integrity.Reading;

/// <summary>
/// Reads one audit line strictly from its exact bytes: the envelope's fields in their one order, nothing before or
/// after them, and the line's own hash checked over the bytes it covers, never over a copy written again.
/// </summary>
internal static class EnvelopeReader
{
    // Where the optional torn field, the record and the hash stand in AuditEnvelope.Fields.
    private const int TornField = 3;
    private const int RecordField = 4;
    private const int HashField = 5;

    private static readonly byte[][] Names = [.. AuditEnvelope.Fields.Select(Encoding.UTF8.GetBytes)];

    /// <summary>The line read back, or why it can't be; a line that isn't JSON at all throws.</summary>
    internal static EnvelopeProblem? Read(ReadOnlySpan<byte> line, out AuditLine? read)
    {
        read = null;
        var json = new Utf8JsonReader(line);

        // The line is one object from its first byte, so nothing may stand before it.
        if (!json.Read()) return EnvelopeProblem.NotJson;
        if (json.TokenType != JsonTokenType.StartObject) return EnvelopeProblem.WrongType;
        if (json.TokenStartIndex != 0) return EnvelopeProblem.StrayBytes;

        if (NameAt(ref json, 0) is { } versionName) return versionName;
        if (!json.Read() || json.TokenType != JsonTokenType.Number || !json.TryGetInt32(out int version))
            return EnvelopeProblem.WrongType;
        if (version != AuditEnvelope.CurrentVersion) return EnvelopeProblem.UnknownVersion;

        if (NameAt(ref json, 1) is { } sequenceName) return sequenceName;
        if (!json.Read() || json.TokenType != JsonTokenType.Number || !json.TryGetInt64(out long sequence)
            || sequence < 1)
            return EnvelopeProblem.WrongType;

        if (NameAt(ref json, 2) is { } previousName) return previousName;
        if (HashAt(ref json, out string? previous) is { } previousProblem) return previousProblem;

        // The record is kept as the bytes it is, whatever fields it holds, since the chain's hash is over those bytes.
        if (TornThenRecord(ref json, out IReadOnlyList<TornBytes> torn) is { } recordName) return recordName;
        if (!json.Read() || json.TokenType != JsonTokenType.StartObject) return EnvelopeProblem.WrongType;
        int recordStart = (int)json.TokenStartIndex;
        json.Skip();
        int recordEnd = (int)json.BytesConsumed;

        if (NameAt(ref json, HashField) is { } hashName) return hashName;
        if (HashAt(ref json, out string? hash) is { } hashProblem) return hashProblem;

        if (EndAt(ref json) is { } endProblem) return endProblem;
        if (json.BytesConsumed != line.Length) return EnvelopeProblem.StrayBytes;

        // Checked last, over the very bytes the line holds, so a change to any field before the hash shows here.
        if (ChainHash.Of(line[..recordEnd]) != hash) return EnvelopeProblem.HashMismatch;

        var envelope = new AuditEnvelope(version, sequence, previous!, hash) { Torn = torn };
        read = new AuditLine(envelope, line.ToArray(), recordStart..recordEnd);
        return null;
    }

    /// <summary>
    /// The record's name, after the torn field when the line names torn bytes, or why it isn't there; the torn
    /// bytes read are handed back.
    /// </summary>
    private static EnvelopeProblem? TornThenRecord(ref Utf8JsonReader json, out IReadOnlyList<TornBytes> torn)
    {
        torn = [];
        json.Read();
        if (json.TokenType == JsonTokenType.EndObject) return EnvelopeProblem.MissingField;

        int field = FieldOf(ref json);
        if (field != TornField) return Misplaced(field, RecordField);
        if (TornReader.Read(ref json, out torn) is { } tornProblem) return tornProblem;

        return NameAt(ref json, RecordField);
    }

    /// <summary>Whether the next token is the field that belongs at this place, or why it isn't.</summary>
    private static EnvelopeProblem? NameAt(ref Utf8JsonReader json, int place)
    {
        json.Read();
        if (json.TokenType == JsonTokenType.EndObject) return EnvelopeProblem.MissingField;

        return Misplaced(FieldOf(ref json), place);
    }

    /// <summary>Nothing when the field is the one at this place, or why it isn't.</summary>
    private static EnvelopeProblem? Misplaced(int field, int place)
    {
        if (field == place) return null;
        if (field < 0) return EnvelopeProblem.UnexpectedField;
        return field < place ? EnvelopeProblem.DuplicateField : EnvelopeProblem.FieldOutOfOrder;
    }

    /// <summary>Whether the envelope closes after its hash, or what stands there instead.</summary>
    private static EnvelopeProblem? EndAt(ref Utf8JsonReader json)
    {
        json.Read();
        if (json.TokenType == JsonTokenType.EndObject) return null;
        return FieldOf(ref json) >= 0 ? EnvelopeProblem.DuplicateField : EnvelopeProblem.UnexpectedField;
    }

    /// <summary>A hash's value, read as the string it must be.</summary>
    private static EnvelopeProblem? HashAt(ref Utf8JsonReader json, out string? hash)
    {
        hash = null;
        if (!json.Read() || json.TokenType != JsonTokenType.String) return EnvelopeProblem.WrongType;

        hash = json.GetString();
        return ChainHash.IsHash(hash) && !json.ValueIsEscaped ? null : EnvelopeProblem.NotAHash;
    }

    /// <summary>
    /// Which of the envelope's fields this property name is, or -1. A name written with escapes is none of them,
    /// since the writer never escapes one.
    /// </summary>
    private static int FieldOf(ref Utf8JsonReader json)
    {
        if (json.ValueIsEscaped) return -1;

        for (int field = 0; field < Names.Length; field++)
            if (json.ValueSpan.SequenceEqual(Names[field]))
                return field;

        return -1;
    }
}
