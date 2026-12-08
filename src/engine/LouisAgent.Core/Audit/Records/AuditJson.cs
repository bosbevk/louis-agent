using System.Text.Json;
using System.Text.Json.Serialization;

namespace LouisAgent.Core.Audit.Records;

/// <summary>
/// How an audit record is written and read as JSON: camelCase names, enums by their names, and nothing a line's kind
/// doesn't hold, leaves out or leaves null where it can't be. A line's bytes are hashed as they were written and never
/// written again, so these options only ever shape new lines.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records, by hand only for bytes</seealso>
internal static class AuditJson
{
    /// <summary>The one set of options every audit record is written and read with.</summary>
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>A record's bytes as a line holds them, written as the base type so its kind comes first.</summary>
    internal static byte[] BytesOf(AuditEvent record) => JsonSerializer.SerializeToUtf8Bytes(record, Options);
}
