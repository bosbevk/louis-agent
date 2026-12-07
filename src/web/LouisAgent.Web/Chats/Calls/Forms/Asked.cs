using System.Text.Json.Serialization;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Web.Chats.Calls.Forms;

/// <summary>
/// What an AskFor call asked the visitor: the agent's words, the question, and the fields drawn as boxes under it.
/// </summary>
/// <param name="Question">What the form asks for.</param>
/// <param name="Fields">The fields, each drawn as a box.</param>
public sealed record Asked(string Question, IReadOnlyList<AskedField> Fields)
{
    /// <summary>
    /// The agent's whole answer, which the visitor reads over the form; none for the box a choice of cards holds,
    /// which sits under its offer's words.
    /// </summary>
    [JsonPropertyName(EndsTurnAttribute.Answer)]
    public string Words { get; init; } = "";
}
