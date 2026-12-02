using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Tools;

/// <summary>
/// How a tool method is described to the model: its name, its <c>[Description]</c> and every parameter's, each with
/// LF line endings whatever the checkout, so the model is sent the same bytes on every machine, and a JSON value
/// marked as an object typed so; and what the tool does to the world, its <see cref="ToolEffect"/>, carried on the
/// function for every reader.
/// </summary>
/// <remarks>
/// One factory that both the catalogue's tools and the engine's own go through, so neither can leave the parameters
/// or the effect out. The parameters are rewritten with Microsoft.Extensions.AI's own hook,
/// <see cref="AIJsonSchemaCreateOptions.TransformSchemaNode"/>, which runs on each schema as it is built, rather than
/// with a wrapper around the finished function.
/// </remarks>
internal static class ToolFunctionOptions
{
    /// <summary>The key a schema holds its description under.</summary>
    private const string DescriptionKey = "description";

    /// <summary>The key a schema holds its type under, and JSON Schema's word for an object.</summary>
    private const string TypeKey = "type";

    /// <inheritdoc cref="TypeKey"/>
    private const string ObjectType = "object";

    /// <summary>
    /// The options a tool method becomes a function with; its own name when none is given, and each named hole in its
    /// description filled from <paramref name="values"/>, the host's limits its tool class states.
    /// </summary>
    public static AIFunctionFactoryOptions For(MethodInfo method, string? name = null,
        IReadOnlyDictionary<string, string>? values = null) => new()
        {
            Name = name,
            Description = method.GetCustomAttribute<DescriptionAttribute>() is { } description
            ? Filled(AgentEngine.Normalise(description.Description), values)
            : null,
            JsonSchemaCreateOptions = new AIJsonSchemaCreateOptions
            {
                TransformSchemaNode = (context, node) => WithObjectType(context, WithLfDescription(node))
            },
            // What the tool does to the world, read once here, so every reader asks the function and never the method.
            AdditionalProperties = new Dictionary<string, object?> { [ToolEffect.Key] = ToolEffect.Of(method) }
        };

    /// <summary>A description with each named hole, as <c>{AsksPerTurn}</c>, replaced by its value.</summary>
    private static string Filled(string description, IReadOnlyDictionary<string, string>? values) =>
        (values ?? new Dictionary<string, string>()).Aggregate(description,
            (text, hole) => text.Replace($"{{{hole.Key}}}", hole.Value, StringComparison.Ordinal));

    /// <summary>A schema with its description, if it has one, in LF line endings.</summary>
    private static JsonNode WithLfDescription(JsonNode node)
    {
        if (node is JsonObject schema && schema[DescriptionKey] is JsonValue value &&
            value.TryGetValue(out string? text))
            schema[DescriptionKey] = AgentEngine.Normalise(text);
        return node;
    }

    /// <summary>
    /// A schema typed as an object when its property is marked <see cref="JsonObjectValueAttribute"/>; any other
    /// left as it is.
    /// </summary>
    private static JsonNode WithObjectType(AIJsonSchemaCreateContext context, JsonNode node)
    {
        if (context.GetCustomAttribute<JsonObjectValueAttribute>() is null) return node;

        // A schema with nothing to say is the boolean true, which takes no keys, so it becomes an object first.
        var schema = node as JsonObject ?? new JsonObject();
        schema[TypeKey] = ObjectType;
        return schema;
    }
}
