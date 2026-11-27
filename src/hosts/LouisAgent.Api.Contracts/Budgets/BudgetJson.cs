using System.Text.Json;
using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts.Budgets;

/// <summary>
/// The one way budgets and their use are written and read: snake_case names as the admin's replies have, enums by
/// their wire names, and strict, so a scope the list doesn't have, a number in place of a name, or a field nobody
/// knows is refused rather than guessed.
/// </summary>
/// <remarks>
/// One options object per wire (ADR 0041), in the contract so the page reads with the options the API wrote with.
/// Nothing is lenient for an older shape (ADR 0049).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is compatible before a sale</seealso>
public static class BudgetJson
{
    /// <summary>Pass this to <c>TypedResults.Json</c> for a budget's reply, and to the client that reads one.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
}
