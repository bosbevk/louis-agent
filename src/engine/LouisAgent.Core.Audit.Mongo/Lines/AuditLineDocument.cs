using System.Diagnostics.CodeAnalysis;
using System.Text;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
using MongoDB.Bson.Serialization.Attributes;

namespace LouisAgent.Core.Audit.Mongo.Lines;

/// <summary>
/// One line of the audit record as its collection keeps it: its place in the chain as its <c>_id</c>, whose index lets
/// one line only hold a place, the writer its record names, and the line's exact bytes as UTF-8 text, never a document
/// rebuilt from them.
/// </summary>
/// <param name="Sequence">The line's place in the chain, counted from 1.</param>
/// <param name="Writer">The writer the line's record names, read from it by the strict reader.</param>
/// <param name="Line">The line's exact bytes, as UTF-8 text.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
internal sealed record AuditLineDocument(
    [property: BsonId] long Sequence,
    [property: BsonElement(AuditLineDocument.WriterField)] string Writer,
    [property: BsonElement(AuditLineDocument.LineField)] string Line)
{
    /// <summary>The collection the format's lines are kept in, as a format is a folder for the file store.</summary>
    public const string Collection = $"{AuditFormat.Folder}.lines";

    /// <summary>The field that names the line's writer.</summary>
    public const string WriterField = "writer";

    /// <summary>The field that holds the line's exact bytes.</summary>
    public const string LineField = "line";

    /// <summary>
    /// The document for a line, its writer read from its record; a record that doesn't read is refused.
    /// </summary>
    public static AuditLineDocument Of(AuditLine line)
    {
        if (!AuditEventReader.TryRead(line.RecordBytes, out AuditEvent? record, out string? reason))
            throw new InvalidDataException(reason);

        return new AuditLineDocument(line.Envelope.Sequence, record.Writer, Encoding.UTF8.GetString(line.Bytes));
    }

    /// <summary>Reads the line back from its exact bytes, or says why it isn't a whole, untouched one.</summary>
    public bool TryRead([NotNullWhen(true)] out AuditLine? line, out EnvelopeProblem? problem) =>
        AuditEnvelope.TryRead(Encoding.UTF8.GetBytes(Line), out line, out problem);
}
