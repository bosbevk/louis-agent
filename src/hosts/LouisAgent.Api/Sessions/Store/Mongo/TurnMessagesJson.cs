using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Sessions.Store.Mongo;

/// <summary>
/// Writes a turn's messages as JSON and reads them back, so what a resumed chat sends the model again is what it was
/// first sent (ADR 0008): Microsoft.Extensions.AI's own JSON, plus two marks on a tool result, <c>failed</c> and
/// <c>plainText</c>, which its JSON drops.
/// </summary>
/// <remarks>
/// The marks are added by a type-info modifier on <see cref="FunctionResultContent" />, System.Text.Json's contract
/// customization. A failed result reads back with a <see cref="ToolFailedException" /> that carries the result's text,
/// and a result that was a string reads back as one rather than as a JSON element, which the model adapters write out
/// quoted. The marks are applied once the whole result is read, so the order the properties arrive in does not matter.
/// </remarks>
internal static class TurnMessagesJson
{
    /// <summary>The mark that says the result failed.</summary>
    private const string FailedMark = "failed";

    /// <summary>The mark that says the result was a string.</summary>
    private const string PlainTextMark = "plainText";

    /// <summary>Microsoft.Extensions.AI's own options, with the two marks on a tool result.</summary>
    private static readonly JsonSerializerOptions Options = OptionsWithMarks();

    /// <summary>
    /// The marks read so far for each result being read, kept until its last property is in.
    /// </summary>
    private static readonly ConditionalWeakTable<FunctionResultContent, ReadMarks> Reading = new();

    /// <summary>The messages as JSON.</summary>
    public static string Write(IEnumerable<ChatMessage> messages) => JsonSerializer.Serialize(messages, Options);

    /// <summary>The messages the JSON holds.</summary>
    public static List<ChatMessage> Read(string json) =>
        JsonSerializer.Deserialize<List<ChatMessage>>(json, Options) ?? [];

    /// <summary>A copy of Microsoft.Extensions.AI's options whose tool result takes the two marks.</summary>
    private static JsonSerializerOptions OptionsWithMarks()
    {
        var options = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions);
        options.TypeInfoResolver = options.TypeInfoResolver!.WithAddedModifier(AddMarks);
        return options;
    }

    /// <summary>Adds the two marks to a tool result's contract, and applies them once it is read.</summary>
    private static void AddMarks(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(FunctionResultContent)) return;

        typeInfo.Properties.Add(Mark(typeInfo, FailedMark,
            result => result.Exception is not null, (marks, on) => marks.Failed = on));
        typeInfo.Properties.Add(Mark(typeInfo, PlainTextMark,
            result => result.Result is string, (marks, on) => marks.PlainText = on));
        typeInfo.OnDeserialized = result => Apply((FunctionResultContent)result);
    }

    /// <summary>A property that is written only when true, and on reading is held for <see cref="Apply" />.</summary>
    private static JsonPropertyInfo Mark(JsonTypeInfo typeInfo, string name, Func<FunctionResultContent, bool> isOn,
        Action<ReadMarks, bool> hold)
    {
        var property = typeInfo.CreateJsonPropertyInfo(typeof(bool), name);
        property.Get = result => isOn((FunctionResultContent)result);
        property.Set = (result, on) => hold(Reading.GetOrCreateValue((FunctionResultContent)result), (bool)on!);
        property.ShouldSerialize = (_, on) => (bool)on!;
        return property;
    }

    /// <summary>Gives a result read back its string and its failure, as the marks said.</summary>
    private static void Apply(FunctionResultContent result)
    {
        if (!Reading.TryGetValue(result, out var marks)) return;
        Reading.Remove(result);

        if (marks.PlainText && result.Result is JsonElement { ValueKind: JsonValueKind.String } text)
            result.Result = text.GetString();
        if (marks.Failed)
            result.Exception = new ToolFailedException(TextOf(result.Result));
    }

    /// <summary>The text of a result: the string itself, or the JSON's own text.</summary>
    private static string TextOf(object? result) => result switch
    {
        string text => text,
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString() ?? string.Empty,
        JsonElement element => element.GetRawText(),
        _ => result?.ToString() ?? string.Empty,
    };

    /// <summary>The marks a result has been read with so far.</summary>
    private sealed class ReadMarks
    {
        public bool Failed { get; set; }
        public bool PlainText { get; set; }
    }
}
