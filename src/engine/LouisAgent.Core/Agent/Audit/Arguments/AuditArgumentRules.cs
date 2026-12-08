using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent.Audit.Arguments.Drafts;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Audit;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Audit.Arguments;

/// <summary>
/// What the audit may keep readable of a tool's arguments, read once when its function is made and carried on it:
/// the values marked <see cref="ReadableInAuditAttribute"/>, by their JSON names. A mark that can't hold stops the
/// host, naming the tool and the field.
/// </summary>
/// <remarks>
/// A descriptor, as <see cref="Tools.ToolEffect"/> is: discovery reads the marks once, with the very options the
/// function reads its arguments with, and attaches the result under <see cref="Key"/>, so the audit never reads an
/// attribute and every name it keeps is the one the model sent.
/// </remarks>
internal sealed class AuditArgumentRules
{
    private AuditArgumentRules(JsonSerializerOptions options, IReadOnlyList<string> readable,
        IReadOnlyList<ReadableDraft> drafts)
    {
        Options = options;
        Readable = readable;
        Drafts = drafts;
    }

    /// <summary>The key the rules sit under in a function's additional properties.</summary>
    public static string Key { get; } = typeof(AuditArgumentRules).FullName!;

    /// <summary>The options the function reads its arguments with.</summary>
    public JsonSerializerOptions Options { get; }

    /// <summary>The JSON names of the fields kept readable, a record's as <c>draft.name</c>.</summary>
    public IReadOnlyList<string> Readable { get; }

    /// <summary>The draft records with marked fields, each read as the binder reads it.</summary>
    public IReadOnlyList<ReadableDraft> Drafts { get; }

    /// <summary>The rules a function carries, or none for one no method of ours made.</summary>
    public static AuditArgumentRules? Of(AITool tool) =>
        tool.AdditionalProperties.TryGetValue(Key, out object? carried) ? carried as AuditArgumentRules : null;

    /// <summary>The rules of a tool method, read with the options its function reads its arguments with.</summary>
    public static AuditArgumentRules For(MethodInfo method, string tool, JsonSerializerOptions options)
    {
        var readable = new List<string>();
        var drafts = new List<ReadableDraft>();
        foreach (var parameter in method.GetParameters().Where(p => !IsSuppliedByTheHost(p.ParameterType)))
        {
            string name = parameter.Name!;
            JsonTypeInfo type = options.GetTypeInfo(parameter.ParameterType);
            if (parameter.IsDefined(typeof(ReadableInAuditAttribute), inherit: false))
            {
                readable.Add(Checked(tool, name, name, type));
                continue;
            }

            // A record with marked fields is a draft, read whole at call time; anything else keeps nothing.
            var fields = type.Kind == JsonTypeInfoKind.Object ? MarkedFieldsOf(type, name, tool) : [];
            if (fields.Count == 0) continue;
            readable.AddRange(fields.Select(field => $"{name}.{field.Name}"));
            drafts.Add(new ReadableDraft(name, type, fields));
        }

        return new AuditArgumentRules(options, readable, drafts);
    }

    /// <summary>
    /// A record's marked fields, each checked, once its constructor marks nothing its property doesn't.
    /// </summary>
    private static List<JsonPropertyInfo> MarkedFieldsOf(JsonTypeInfo record, string parameter, string tool)
    {
        if (MarkedOnItsConstructorAlone(record).FirstOrDefault() is { } unmarked)
            throw Misplaced(tool, $"{parameter}.{unmarked}");

        var marked = record.Properties
            .Where(field => field.AttributeProvider?.IsDefined(typeof(ReadableInAuditAttribute), false) == true)
            .ToList();
        foreach (var field in marked)
            _ = Checked(tool, $"{parameter}.{field.Name}", field.Name, record.Options.GetTypeInfo(field.PropertyType));
        return marked;
    }

    /// <summary>
    /// The JSON names of a record's fields marked on its constructor's parameter but not on the property, where the
    /// serializer, and so the audit, never sees the mark.
    /// </summary>
    private static IEnumerable<string> MarkedOnItsConstructorAlone(JsonTypeInfo record) =>
        from constructor in record.Type.GetConstructors()
        from parameter in constructor.GetParameters()
        where parameter.IsDefined(typeof(ReadableInAuditAttribute), inherit: false)
        let field = record.Properties.FirstOrDefault(field =>
            (field.AttributeProvider as MemberInfo)?.Name == parameter.Name)
        where field?.AttributeProvider?.IsDefined(typeof(ReadableInAuditAttribute), false) != true
        select field?.Name ?? parameter.Name!;

    /// <summary>
    /// A marked field's name, once it is one plain value named for no secret; otherwise the host stops.
    /// </summary>
    private static string Checked(string tool, string path, string name, JsonTypeInfo type)
    {
        if (!IsOnePlainValue(type) || AuditSecretNames.IsSecret(name)) throw Misplaced(tool, path);
        return path;
    }

    /// <summary>
    /// A value the serializer writes whole, a string, a number, a flag or a choice: never an object, a list, a
    /// dictionary, or JSON the model shapes itself.
    /// </summary>
    private static bool IsOnePlainValue(JsonTypeInfo type)
    {
        Type value = Nullable.GetUnderlyingType(type.Type) ?? type.Type;
        return type.Kind == JsonTypeInfoKind.None && value != typeof(object) && value != typeof(JsonElement)
               && value != typeof(JsonDocument) && !typeof(JsonNode).IsAssignableFrom(value);
    }

    /// <summary>A parameter the host fills, never the model, so never an argument the audit sees.</summary>
    private static bool IsSuppliedByTheHost(Type type) =>
        type == typeof(CancellationToken) || type == typeof(IServiceProvider) || type == typeof(AIFunctionArguments);

    /// <summary>The refusal that stops the host for a mark that can't hold.</summary>
    private static InvalidOperationException Misplaced(string tool, string field)
    {
        var misplaced = new CatalogReadableMarkMisplacedHoles(tool, field);
        return new InvalidOperationException(
            MessageText.Format(AgentErrorMessage.CatalogReadableMarkMisplaced, misplaced));
    }
}
