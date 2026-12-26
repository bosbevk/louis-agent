using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Llm.UsageMapping;

/// <summary>
/// The most tokens a request can have used, for one that ended before the provider said how many it did.
/// </summary>
internal static class MostTokens
{
    /// <summary>Messages as JSON with nothing added to read it by, so its length is close to what was sent.</summary>
    private static readonly JsonSerializerOptions Compact = new(AIJsonUtilities.DefaultOptions)
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// The bound for a request as it was sent: <paramref name="prompt"/> where the provider counted it, and the whole
    /// reply it was allowed.
    /// </summary>
    public static UsageTokens Of(IEnumerable<ChatMessage> messages, ChatOptions? options, UsageTokens? prompt)
    {
        // Not counted: how much of it was cached isn't known either, so those kinds stay unsaid.
        var sent = prompt ?? new UsageTokens(BytesOf(messages, options), null, null, null, null);
        return sent with { Output = options?.MaxOutputTokens ?? LlmLimits.MaxOutputTokens };
    }

    /// <summary>How many bytes the prompt is: a token is one byte or more, so it can't have been more tokens.</summary>
    private static long BytesOf(IEnumerable<ChatMessage> messages, ChatOptions? options) =>
        messages.Sum(BytesOf) + BytesOf(options?.Instructions) + (options?.Tools ?? []).Sum(BytesOf);

    /// <summary>
    /// How many bytes a message is as JSON, or its pieces counted one by one when it can't be written so.
    /// </summary>
    private static long BytesOf(ChatMessage message) =>
        BytesAsJson(message) ?? BytesOf(message.Role.Value) + message.Contents.Sum(BytesOf);

    /// <summary>How many bytes a tool is as the model reads it: its name, its description and its schema.</summary>
    private static long BytesOf(AITool tool)
    {
        long words = BytesOf(tool.Name) + BytesOf(tool.Description);
        return tool is AIFunctionDeclaration { JsonSchema: { ValueKind: not JsonValueKind.Undefined } schema }
            ? words + BytesOfValue(schema)
            : words;
    }

    /// <summary>
    /// How many bytes one piece of a message is, as JSON. A call or a result that can't be written so is counted value
    /// by value, since only one of them may be the trouble.
    /// </summary>
    private static long BytesOf(AIContent content) => BytesAsJson(content) ?? content switch
    {
        FunctionCallContent call => BytesOf(call.CallId) + BytesOf(call.Name) +
                                    (call.Arguments ?? Enumerable.Empty<KeyValuePair<string, object?>>())
                                    .Sum(argument => BytesOf(argument.Key) + BytesOfValue(argument.Value)),
        FunctionResultContent result => BytesOf(result.CallId) + BytesOfValue(result.Result),
        TextReasoningContent thinking => BytesOf(thinking.Text) + BytesOf(thinking.ProtectedData),
        DataContent data => BytesOf(data.Uri),
        _ => BytesOf(TextOf(content)),
    };

    /// <summary>
    /// How many bytes a value is, as JSON or by its own text: what can't be written as JSON can't have been sent as it
    /// either.
    /// </summary>
    private static long BytesOfValue(object? value) => BytesAsJson(value) ?? BytesOf(TextOf(value));

    /// <summary>How many bytes a text is; none is 0.</summary>
    private static long BytesOf(string? text) => Encoding.UTF8.GetByteCount(text ?? "");

    /// <summary>How many bytes the value is written as JSON, or none when it can't be.</summary>
    private static long? BytesAsJson<T>(T value)
    {
        try
        {
            return JsonSerializer.SerializeToUtf8Bytes(value, Compact).LongLength;
        }
        catch (Exception)
        {
            // Whatever a tool handed back may throw anything here, and the request's own end must still be told.
            return null;
        }
    }

    /// <summary>The value's own text: a JSON value's as it was written, half a character pair and all.</summary>
    private static string? TextOf(object? value)
    {
        try
        {
            return value is JsonElement json ? json.GetRawText() : value?.ToString();
        }
        catch (Exception)
        {
            // With no JSON and no text, there is nothing of it a provider can have been sent.
            return null;
        }
    }
}
