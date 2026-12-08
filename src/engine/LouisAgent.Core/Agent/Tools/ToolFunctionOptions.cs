using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Catalog;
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

    /// <summary>The key a schema holds its default under.</summary>
    private const string DefaultKey = "default";

    /// <summary>The key a schema holds its properties under, a parameter's schema among them.</summary>
    private const string PropertiesKey = "properties";

    /// <summary>
    /// The options a tool method becomes a function with; its own name when none is given, and each named hole in its
    /// description filled from <paramref name="values"/>, the host's limits its tool class states. A method that
    /// doesn't declare its effect is refused, naming it and its class.
    /// </summary>
    public static AIFunctionFactoryOptions For(MethodInfo method, string? name = null,
        IReadOnlyDictionary<string, string>? values = null)
    {
        if (!method.IsDefined(typeof(ToolEffectAttribute), inherit: true))
        {
            var undeclared = new CatalogToolEffectUndeclaredHoles(name ?? method.Name,
                method.DeclaringType?.FullName ?? method.Module.Name);
            throw new InvalidOperationException(
                MessageText.Format(AgentErrorMessage.CatalogToolEffectUndeclared, undeclared));
        }

        // The options the function reads its arguments with, named here so the audit's rules read with the same ones.
        JsonSerializerOptions arguments = AIJsonUtilities.DefaultOptions;
        var rules = AuditArgumentRules.For(method, name ?? method.Name, arguments);

        return new AIFunctionFactoryOptions
        {
            Name = name,
            SerializerOptions = arguments,
            Description = method.GetCustomAttribute<DescriptionAttribute>() is { } description
                ? Filled(AgentEngine.Normalise(description.Description), values)
                : null,
            JsonSchemaCreateOptions = new AIJsonSchemaCreateOptions
            {
                TransformSchemaNode = (context, node) => WithObjectType(context, WithLfDescription(node)),
                TransformOptions = ObjectParameters(method)
            },
            // What the tool does to the world, and what the audit may keep readable of its arguments, read once here,
            // so every reader asks the function and never the method.
            AdditionalProperties = new Dictionary<string, object?>
            {
                [ToolEffect.Key] = ToolEffect.Of(method),
                [AuditArgumentRules.Key] = rules
            }
        };
    }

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
        return context.GetCustomAttribute<JsonObjectValueAttribute>() is null ? node : AsObject(node);
    }

    /// <summary>
    /// The method's parameters marked <see cref="JsonObjectValueAttribute"/>, typed as objects once the schema is
    /// built, since the hook that builds it doesn't see a method parameter's attributes; none when none is marked.
    /// </summary>
    private static AIJsonSchemaTransformOptions? ObjectParameters(MethodInfo method)
    {
        var marked = method.GetParameters()
            .Where(parameter => parameter.IsDefined(typeof(JsonObjectValueAttribute)))
            .Select(parameter => parameter.Name!)
            .ToHashSet();
        if (marked.Count == 0) return null;

        return new AIJsonSchemaTransformOptions
        {
            TransformSchemaNode = (context, node) =>
                context.Path is [PropertiesKey, var name] && marked.Contains(name) ? AsObject(node) : node
        };
    }

    /// <summary>
    /// A schema typed as an object, with no default: an object left out is said by leaving it out, and the boolean
    /// schema true, which takes no keys, becomes an object first.
    /// </summary>
    private static JsonObject AsObject(JsonNode node)
    {
        var schema = node as JsonObject ?? new JsonObject();
        schema[TypeKey] = ObjectType;
        schema.Remove(DefaultKey);
        return schema;
    }
}
