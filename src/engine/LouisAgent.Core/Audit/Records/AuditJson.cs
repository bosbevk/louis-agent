using System.Text.Json;
using System.Text.Json.Serialization;

namespace LouisAgent.Core.Audit.Records;

/// <summary>
/// How an audit record is written as JSON: camelCase names and enums by their names. A line's bytes are hashed as
/// they were written and never written again, so these options only ever shape new lines.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records, by hand only for bytes</seealso>
internal static class AuditJson
{
    /// <summary>The one set of options every audit record is written and read with.</summary>
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };
}
