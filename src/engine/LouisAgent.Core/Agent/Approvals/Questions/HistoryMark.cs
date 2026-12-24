using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Questions;

/// <summary>
/// A mark the engine leaves on a question or an answer in a chat's history. It is saved with the chat, so it is still
/// there when the chat comes back.
/// </summary>
/// <param name="Name">The mark's name among the content's own properties.</param>
internal sealed record HistoryMark(string Name)
{
    /// <summary>Puts the mark on this question or answer, and gives it back.</summary>
    public TContent PutOn<TContent>(TContent content) where TContent : AIContent
    {
        content.AdditionalProperties ??= [];
        content.AdditionalProperties[Name] = true;
        return content;
    }

    /// <summary>Whether this question or answer carries the mark.</summary>
    public bool IsOn(AIContent content) =>
        content.AdditionalProperties?.TryGetValue(Name, out var value) == true &&
        value is true or JsonElement { ValueKind: JsonValueKind.True }; // A saved chat read back holds a JSON true.
}
