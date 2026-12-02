using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Budgets.Messages;
using LouisAgent.Api.Budgets.Messages.Holes;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Choices;
using MongoDB.Bson.Serialization.Attributes;

namespace LouisAgent.Api.Budgets.Store.Mongo;

/// <summary>
/// A budget as the <c>budgets</c> collection keeps it: its id as the document's, its choices by their wire names, and
/// its limit and warnings as MongoDB's own decimals, which driver 3 writes for a <c>decimal</c> by default.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
internal sealed record BudgetDocument(
    [property: BsonId] string Id,
    [property: BsonElement("for")] string For,
    [property: BsonElement("scope")] string Scope,
    [property: BsonElement("limit_usd")] decimal LimitUsd,
    [property: BsonElement("warn_at")] List<decimal> WarnAt,
    [property: BsonElement("action")] string Action)
{
    /// <summary>The document for a budget.</summary>
    public static BudgetDocument Of(Budget budget) =>
        new(budget.Id, budget.For.Wire(), budget.Scope.Wire(), budget.LimitUsd, [.. budget.WarnAt],
            budget.Action.Wire());

    /// <summary>
    /// The budget as the store hands it back. A choice the store doesn't know means the document was written by
    /// something else, so it fails loud rather than becoming another budget than the one an admin set.
    /// </summary>
    public Budget ToBudget() =>
        new(Id, Choice<BudgetFor>(For), Choice<BudgetScope>(Scope), LimitUsd, WarnAt, Choice<BudgetAction>(Action));

    /// <summary>
    /// A stored wire name back to its choice. The parser says yes with no choice for an empty name, so the choice
    /// itself is what is asked for.
    /// </summary>
    private T Choice<T>(string wire) where T : struct, Enum
    {
        if (SettingChoice.TryParse(wire, out T? choice) && choice is { } known) return known;
        var unknown = new UnknownStoredChoiceHoles(Id, wire);
        throw new InvalidOperationException(MessageText.Format(BudgetMessage.UnknownStoredChoice, unknown));
    }
}
