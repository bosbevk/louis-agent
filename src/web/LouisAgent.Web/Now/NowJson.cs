using System.Text.Json;
using System.Text.Json.Serialization;

namespace LouisAgent.Web.Now;

/// <summary>The one way the report is written by its host and read by its page.</summary>
/// <remarks>
/// One options object for one wire: names in camelCase as the web writes them, a field the page doesn't know is an
/// error, and so is a missing one, so the host and the page can't drift apart without a test seeing it. A choice,
/// such as a piece's phase, travels by its wire name, never as a number.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public static class NowJson
{
    /// <summary>The report's options.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };
}
