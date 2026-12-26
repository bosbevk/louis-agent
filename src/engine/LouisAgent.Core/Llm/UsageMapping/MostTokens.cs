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
        JsonSerializer.SerializeToUtf8Bytes(messages, Compact).LongLength
        + Encoding.UTF8.GetByteCount(options?.Instructions ?? "")
        + (options?.Tools ?? []).Sum(BytesOf);

    /// <summary>How many bytes a tool is as the model reads it: its name, its description and its schema.</summary>
    private static long BytesOf(AITool tool)
    {
        long words = Encoding.UTF8.GetByteCount(tool.Name) + Encoding.UTF8.GetByteCount(tool.Description);
        return tool is AIFunctionDeclaration { JsonSchema: { ValueKind: not JsonValueKind.Undefined } schema }
            ? words + JsonSerializer.SerializeToUtf8Bytes(schema, Compact).LongLength
            : words;
    }
}
