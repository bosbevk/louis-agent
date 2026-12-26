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
/// <remarks>
/// The three numbers are Claude's, the highest of any of its models; a model of another provider may have its own.
/// </remarks>
/// <seealso href="https://platform.claude.com/docs/en/build-with-claude/context-windows">Claude: context windows</seealso>
/// <seealso href="https://platform.claude.com/docs/en/build-with-claude/vision">Claude: what a picture costs</seealso>
/// <seealso href="https://platform.claude.com/docs/en/agents-and-tools/tool-use/overview">Claude: what tools add</seealso>
internal static class MostTokens
{
    /// <summary>The largest prompt a model takes: its whole context window.</summary>
    private const int LargestPrompt = 1_000_000;

    /// <summary>The most tokens a model makes of one picture; a larger one is made smaller before it is read.</summary>
    private const int LargestPicture = 4_784;

    /// <summary>The most tokens of the provider's own words about using tools, added to a request that has any.</summary>
    private const int WordsAboutTools = 804;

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
        var sent = prompt ?? new UsageTokens(PromptOf([.. messages], options), null, null, null, null);
        return sent with { Output = options?.MaxOutputTokens ?? LlmLimits.MaxOutputTokens };
    }

    /// <summary>
    /// The most tokens an uncounted prompt can have been: its bytes, since a token is one byte or more, with what they
    /// don't show added. One holding a piece nothing here can bound counts as the largest a model takes.
    /// </summary>
    private static long PromptOf(ChatMessage[] messages, ChatOptions? options)
    {
        AIContent[] pieces = [.. messages.SelectMany(message => message.Contents).SelectMany(PiecesOf)];
        long bound = messages.Sum(BytesOf) + BytesOf(options?.Instructions) + BytesOf(options?.Tools ?? [])
                     + (long)LargestPicture * pieces.Count(IsAPicture);
        return pieces.Any(HasNoBound) ? Math.Max(bound, LargestPrompt) : bound;
    }

    /// <summary>What a model is handed of a piece: itself, or for a tool's result the files and pictures in it.</summary>
    private static AIContent[] PiecesOf(AIContent piece)
    {
        try
        {
            return piece is not FunctionResultContent result
                ? [piece]
                : result.Result switch
                {
                    AIContent one => [one],
                    IEnumerable<AIContent> many => [.. many],
                    _ => [],
                };
        }
        catch (Exception)
        {
            // A list that can't be read here can't have been sent either.
            return [];
        }
    }

    /// <summary>Whether a piece is a picture, which is read by its size when drawn, whatever its bytes are.</summary>
    private static bool IsAPicture(AIContent piece) => piece switch
    {
        DataContent data => data.HasTopLevelMediaType(PictureMedia),
        UriContent address => address.HasTopLevelMediaType(PictureMedia),
        HostedFileContent file => file.HasTopLevelMediaType(PictureMedia),
        _ => false,
    };

    /// <summary>
    /// Whether a piece may be any number of tokens: a file sent by its address or its id, or one whose pages are read
    /// as pictures too, such as a PDF.
    /// </summary>
    private static bool HasNoBound(AIContent piece) => piece switch
    {
        _ when IsAPicture(piece) => false,
        DataContent data => !data.HasTopLevelMediaType(TextMedia),
        UriContent or HostedFileContent => true,
        _ => false,
    };

    /// <summary>The start of every picture's media type, such as <c>image/png</c>.</summary>
    private const string PictureMedia = "image";

    /// <summary>The start of every text's media type, such as <c>text/plain</c>.</summary>
    private const string TextMedia = "text";

    /// <summary>
    /// How many bytes the tools are, and the most the provider's own words about them can be; none adds nothing.
    /// </summary>
    private static long BytesOf(ICollection<AITool> tools) =>
        tools.Count == 0 ? 0 : tools.Sum(BytesOf) + WordsAboutTools;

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
