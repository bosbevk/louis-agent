using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LouisAgent.Abstractions.Logging.Content;

/// <summary>
/// What a log line shows of a value it was given: by default a keyed hash and its length, as
/// <c>#3f9c0a1b2d4e (10)</c>, since a user's words reach a log through any argument; with <c>Agent:LogContent</c> set
/// <c>full</c>, the values, for a developer's own machine.
/// </summary>
public static class LogContent
{
    /// <summary>How many hex digits of the hash a line shows.</summary>
    private const int HashDigits = 12;

    /// <summary>How long a tool call's arguments may run on their line before they are cut.</summary>
    internal const int ArgumentsShown = 2000;

    /// <summary>
    /// The process's key, random and never written down, so equal values in one process still match while nobody can
    /// reverse a hash by hashing a list of guesses, as they could a plain SHA-256.
    /// </summary>
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);

    private static volatile LogContentMode _mode = LogContentMode.Hashed;

    /// <summary>Sets what every line shows from now on; the key stays, so lines before and after hash alike.</summary>
    public static void Use(LogContentMode mode) => _mode = mode;

    /// <summary>
    /// One value as a log line shows it; <paramref name="cut"/> shortens it with <c>...</c> where the mode is
    /// <c>Full</c>. A null is written <c>null</c> in both modes.
    /// </summary>
    public static string Of(string? value, int? cut = null) => value switch
    {
        null => "null",
        _ when _mode == LogContentMode.Hashed => Hash(value, Key),
        _ => cut is { } limit ? Cut(value, limit) : value,
    };

    /// <summary>
    /// A tool call's arguments, cut at <see cref="ArgumentsShown"/>: <c>Full</c> is their JSON; <c>Hashed</c> is
    /// <c>name=#… (n)</c> for each name the tool declares, in the order the model sent them, then the names it doesn't
    /// as one count and hash, since a name the model made up can be anything, an email address too.
    /// </summary>
    public static string OfArguments(IDictionary<string, object?>? arguments, IReadOnlyCollection<string> declared)
    {
        if (arguments is null || _mode == LogContentMode.Full) return Bounded(JsonOf(arguments));
        if (arguments.Count == 0) return "{}";

        var known = declared.ToHashSet(StringComparer.Ordinal);
        var shown = arguments.Where(a => known.Contains(a.Key)).Select(a => $"{a.Key}={ArgumentOf(a.Value)}");
        var strays = arguments.Where(a => !known.Contains(a.Key)).OrderBy(a => a.Key, StringComparer.Ordinal).ToList();
        IEnumerable<string> parts = strays.Count == 0 ? shown : [.. shown, Undeclared(strays)];
        return Bounded(string.Join(", ", parts));
    }

    /// <summary>
    /// A tool call's arguments as JSON, which never throws: a value .NET can't write again, such as an escaped lone
    /// surrogate or arrays nested as deep as the serializer goes, is written as the JSON the model sent.
    /// </summary>
    public static string JsonOf(IDictionary<string, object?>? arguments)
    {
        try
        {
            return JsonSerializer.Serialize(arguments);
        }
        catch (Exception failure) when (IsUnwritable(failure))
        {
            return AsSent(arguments!);
        }
    }

    /// <summary>
    /// One argument: a string hashed as its text, unescaped and without its quotes, so the same town has one hash
    /// whether the tool call or the shop's own line logs it; anything else as its compact JSON.
    /// </summary>
    private static string ArgumentOf(object? value) => value switch
    {
        null or JsonElement { ValueKind: JsonValueKind.Null } => "null",
        _ => Hash(TextOf(value), Key),
    };

    /// <summary>
    /// The names the tool doesn't declare, with their values, as one count and one hash, the same whatever order they
    /// came in and different for any other set.
    /// </summary>
    private static string Undeclared(IReadOnlyList<KeyValuePair<string, object?>> strays)
    {
        // Each name and value goes in after its length, so no two sets of strays join into the same text.
        string named = string.Concat(strays.Select(stray => $"{Prefixed(stray.Key)}{Prefixed(TextOf(stray.Value))}"));
        return $"undeclared({strays.Count})={Hash(named, Key)}";
    }

    /// <summary>A text after its length and a colon, so where it ends is never in doubt.</summary>
    private static string Prefixed(string text) => $"{text.Length}:{text}";

    /// <summary>The text a value is hashed as: a string as itself, anything else as its JSON.</summary>
    private static string TextOf(object? value)
    {
        try
        {
            return value switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString()!,
                _ => JsonSerializer.Serialize(value),
            };
        }
        catch (Exception failure) when (IsUnwritable(failure))
        {
            // What .NET can't read back as text is hashed as the JSON the model sent, the one text it always has.
            return value is JsonElement element ? element.GetRawText() : $"{value}";
        }
    }

    /// <summary>
    /// Each value as the model sent it, since the serializer refused the whole: a value it can write as itself, and
    /// one it can't as a string holding the JSON the model sent, so the whole stays one line of escaped JSON.
    /// </summary>
    private static string AsSent(IDictionary<string, object?> arguments)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (name, value) in arguments)
            {
                writer.WritePropertyName(name);
                if (TryValueJson(value) is { } json) writer.WriteRawValue(json);
                else writer.WriteStringValue(value is JsonElement element ? element.GetRawText() : $"{value}");
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>One value as the serializer's compact, escaped JSON, or none when it refuses it.</summary>
    private static string? TryValueJson(object? value)
    {
        try
        {
            return JsonSerializer.Serialize(value);
        }
        catch (Exception failure) when (IsUnwritable(failure))
        {
            return null;
        }
    }

    /// <summary>The ways the serializer refuses a value it can't write.</summary>
    private static bool IsUnwritable(Exception failure) =>
        failure is JsonException or InvalidOperationException or NotSupportedException or ArgumentException;

    /// <summary>The arguments' line, cut at their bound.</summary>
    private static string Bounded(string line) => Cut(line, ArgumentsShown);

    /// <summary>
    /// The text whole when it fits, else cut at the limit, never between a surrogate pair, with the mark.
    /// </summary>
    private static string Cut(string text, int limit)
    {
        if (text.Length <= limit) return text;
        int end = limit > 0 && char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit;
        return $"{text[..end]}...";
    }

    /// <summary>
    /// The keyed hash and the length of <paramref name="value"/>, apart so a test can show that two keys hash one value
    /// differently.
    /// </summary>
    internal static string Hash(string value, byte[] key)
    {
        string digits = Convert.ToHexStringLower(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(value)));
        return $"#{digits[..HashDigits]} ({value.Length})";
    }
}
