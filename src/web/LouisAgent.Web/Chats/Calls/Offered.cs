using System.Text.Json.Serialization;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Web.Chats.Calls;

/// <summary>
/// What an Offer call put to the visitor: the agent's words, the question, and the choices drawn as cards under it.
/// </summary>
/// <param name="Question">What the choices answer.</param>
/// <param name="Choices">The choices, each drawn as a card.</param>
public sealed record Offered(string Question, IReadOnlyList<OfferChoice> Choices)
{
    /// <summary>The agent's whole answer, which the visitor reads over the cards.</summary>
    [JsonPropertyName(EndsTurnAttribute.Answer)]
    public string Words { get; init; } = "";
}
