using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Messages.Holes.Errors;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LouisAgent.Choices;

namespace LouisAgent.Composition.Logging.Content;

/// <summary>
/// What a log line shows of a value it was given: by default a keyed hash and its length, as
/// <c>#3f9c0a1b2d4e (10)</c>, since a user's words reach a log through any argument; with <c>Agent:LogContent</c> set
/// <c>full</c>, the values, for a developer's own machine.
/// </summary>
public static class LogContent
{
    /// <summary>How many hex digits of the hash a line shows.</summary>
    private const int HashDigits = 12;

    /// <summary>
    /// The process's key, random and never written down, so equal values in one process still match while nobody can
    /// reverse a hash by hashing a list of guesses, as they could a plain SHA-256.
    /// </summary>
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);

    private static volatile LogContentMode _mode = LogContentMode.Hashed;

    /// <summary>Sets what every line shows from now on; the key stays, so lines before and after hash alike.</summary>
    public static void Use(LogContentMode mode) => _mode = mode;

    /// <summary>
    /// Agent:LogContent, parsed once where it enters: unset or blank is <see cref="LogContentMode.Hashed"/>; anything
    /// unknown throws.
    /// </summary>
    public static LogContentMode ModeOf(string? setting)
    {
        var unknown = new UnknownLogContentHoles(setting?.Trim(),
            string.Join(" or ", SettingChoice.Names<LogContentMode>()));
        if (!SettingChoice.TryParse(setting, out LogContentMode? mode))
            throw new ArgumentException(MessageText.Format(TextErrorMessage.UnknownLogContent, unknown));
        return mode ?? LogContentMode.Hashed;
    }

    /// <summary>
    /// One value as a log line shows it; <paramref name="cut"/> shortens it with <c>...</c> where the mode is
    /// <c>Full</c>. A null is written <c>null</c> in both modes.
    /// </summary>
    public static string Of(string? value, int? cut = null) => value switch
    {
        null => "null",
        _ when _mode == LogContentMode.Hashed => Hash(value, Key),
        _ => cut is { } limit && value.Length > limit ? $"{value[..limit]}..." : value,
    };

    /// <summary>
    /// A tool call's arguments: <c>Full</c> is their JSON; <c>Hashed</c> is <c>name=#… (n)</c> for each, in order. The
    /// names stay: they say what was asked, not what about.
    /// </summary>
    public static string OfArguments(IDictionary<string, object?>? arguments)
    {
        if (arguments is null || _mode == LogContentMode.Full) return JsonSerializer.Serialize(arguments);
        if (arguments.Count == 0) return "{}";

        return string.Join(", ", arguments.Select(a => $"{a.Key}={ArgumentOf(a.Value)}"));
    }

    /// <summary>
    /// One argument: a string hashed as its text, unescaped and without its quotes, so the same town has one hash
    /// whether the tool call or the shop's own line logs it; anything else as its compact JSON.
    /// </summary>
    private static string ArgumentOf(object? value) => value switch
    {
        null or JsonElement { ValueKind: JsonValueKind.Null } => "null",
        string text => Hash(text, Key),
        JsonElement { ValueKind: JsonValueKind.String } element => Hash(element.GetString()!, Key),
        _ => Hash(JsonSerializer.Serialize(value), Key),
    };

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
