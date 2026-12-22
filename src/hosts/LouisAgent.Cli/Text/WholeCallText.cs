using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Text;

/// <summary>
/// A call as the person is asked about it: every value whole, written as JSON, so what they read is what would run.
/// Core's <c>ToolCallText</c> is the short form, for a status line.
/// </summary>
internal static class WholeCallText
{
    /// <summary>Every argument with its value, as <c>amount=5, to="Bob"</c>.</summary>
    public static string DescribeArguments(IDictionary<string, object?>? arguments) =>
        string.Join(", ", (arguments ?? new Dictionary<string, object?>())
            .Select(argument => $"{DescribeName(argument.Key)}={Describe(argument.Value)}"));

    /// <summary>A tool's or an argument's name: bare when it is a plain one, else in quotes.</summary>
    public static string DescribeName(string name) => IsPlain(name) ? name : VisibleText.Quote(name);

    /// <summary>The name holds only letters, digits and joining marks, so it can't pass for anything else.</summary>
    private static bool IsPlain(string name) =>
        name.Length > 0 && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '_' or '-' or '.');

    /// <summary>One value, a text in quotes and anything else as the JSON it is.</summary>
    private static string Describe(object? value) => value switch
    {
        string text => VisibleText.Quote(text),
        JsonElement json => DescribeWholeJson(json),
        _ => DescribeWholeJson(JsonSerializer.SerializeToElement(value, AIJsonUtilities.DefaultOptions))
    };

    /// <summary>A value of JSON, however deep, or as the model sent it when a text in it can't be read.</summary>
    private static string DescribeWholeJson(JsonElement json)
    {
        try
        {
            return DescribeJson(json);
        }
        catch (InvalidOperationException)
        {
            // A text with half of a surrogate pair can't be read as a string, but the JSON holds that half as a code.
            return VisibleText.WriteCodes(json.GetRawText());
        }
    }

    /// <summary>A JSON value on one line, each text in it and each name quoted the same way.</summary>
    private static string DescribeJson(JsonElement json) => json.ValueKind switch
    {
        JsonValueKind.String => VisibleText.Quote(json.GetString()!),
        JsonValueKind.Array => $"[{string.Join(",", json.EnumerateArray().Select(DescribeJson))}]",
        JsonValueKind.Object => $"{{{string.Join(",", json.EnumerateObject().Select(DescribeProperty))}}}",
        _ => json.GetRawText()
    };

    /// <summary>One property of an object, its name and its value.</summary>
    private static string DescribeProperty(JsonProperty property) =>
        $"{VisibleText.Quote(property.Name)}:{DescribeJson(property.Value)}";
}
