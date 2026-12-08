using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace LouisAgent.Core.Agent.Audit.Arguments.Drafts;

/// <summary>
/// A tool's draft record with fields marked readable: it reads a sent draft exactly as the tool's binder reads it, so
/// the fields the audit keeps are the ones the method received, never a decoy sent beside them.
/// </summary>
/// <param name="Parameter">The draft's parameter, by the name the model sends.</param>
/// <param name="Type">How the function's serializer reads the draft.</param>
/// <param name="Fields">Its marked fields, in the record's order.</param>
internal sealed record ReadableDraft(string Parameter, JsonTypeInfo Type, IReadOnlyList<JsonPropertyInfo> Fields)
{
    /// <summary>
    /// Each marked field's path and value, as <c>draft.name</c>, from the draft as the binder reads it; none when the
    /// binder couldn't read it, so the draft is kept only as its whole hash. Reading never throws.
    /// </summary>
    public IReadOnlyList<(string Path, object? Value)> FieldsOf(object? sent)
    {
        try
        {
            // A field's getter is the record's own code, so it may fail too, and then no field is kept.
            if (Read(sent) is not { } draft) return [];
            return [.. Fields.Select(field => ($"{Parameter}.{field.Name}", field.Get!(draft)))];
        }
        catch (Exception)
        {
            return [];
        }
    }

    /// <summary>
    /// The draft as the binder makes it: the value itself when it is one already, JSON read with the function's
    /// options, and anything else written as JSON and read back.
    /// </summary>
    private object? Read(object? sent) =>
        sent switch
        {
            null => null,
            _ when Type.Type.IsInstanceOfType(sent) => sent,
            JsonElement element => JsonSerializer.Deserialize(element, Type),
            JsonDocument document => JsonSerializer.Deserialize(document, Type),
            JsonNode node => JsonSerializer.Deserialize(node, Type),
            _ => JsonSerializer.Deserialize(JsonSerializer.SerializeToElement(sent, sent.GetType(), Type.Options),
                Type)
        };
}
