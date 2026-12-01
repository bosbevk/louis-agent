using System.Reflection;
using System.Text.Json.Serialization;
using LouisAgent.Choices.Messages;

namespace LouisAgent.Choices;

/// <summary>
/// The one parser for a setting that names one of a fixed set (ADR 0024): its name with the case ignored, its wire
/// name (ADR 0043), or an alias, read once where the setting enters, never a number. The names a "supported" message
/// lists come from the enum itself, so they can't drift from what the code accepts.
/// </summary>
/// <remarks>
/// A member that travels as text other than its name says so with <see cref="WireNameAttribute"/>, .NET's own
/// <see cref="JsonStringEnumMemberNameAttribute"/> underneath, so parsing and JSON can't disagree; another name a
/// setting may give it is a <see cref="SettingAliasAttribute"/> on the member.
/// </remarks>
public static class SettingChoice
{
    /// <summary>
    /// False only for a value that names nothing. A value that isn't set is no choice (<paramref name="choice"/> null,
    /// true), so a caller can fall back to its default.
    /// </summary>
    public static bool TryParse<T>(string? value, out T? choice, IReadOnlyDictionary<string, T>? aliases = null)
        where T : struct, Enum
    {
        choice = null;
        string text = value?.Trim() ?? "";
        if (text.Length == 0) return true;

        foreach (var (member, wire) in Table<T>.Members)
            if (string.Equals(member.ToString(), text, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(wire, text, StringComparison.OrdinalIgnoreCase))
            {
                choice = member;
                return true;
            }

        var alias = Table<T>.Aliases.Concat(aliases ?? new Dictionary<string, T>())
            .FirstOrDefault(a => string.Equals(a.Key, text, StringComparison.OrdinalIgnoreCase));
        if (alias.Key is null) return false;

        choice = alias.Value;
        return true;
    }

    /// <summary>
    /// The text a member travels as: its <see cref="JsonStringEnumMemberNameAttribute"/>, else its own name in lower
    /// case. A value the enum does not define is an <see cref="ArgumentOutOfRangeException"/> naming both.
    /// </summary>
    public static string Wire<T>(T member) where T : struct, Enum
    {
        foreach (var (known, wire) in Table<T>.Members)
            if (EqualityComparer<T>.Default.Equals(known, member))
                return wire;
        throw new ArgumentOutOfRangeException(nameof(member), member,
            ChoiceText.Format(ChoiceMessage.ValueNotDefined, typeof(T).Name, member));
    }

    /// <summary>The enum's wire names, in the order it declares them: what a "supported" message lists.</summary>
    public static IReadOnlyList<string> Names<T>() where T : struct, Enum => [.. Table<T>.Members.Select(m => m.Wire)];

    /// <summary>One enum's members with the text each travels as, and their aliases, read once per enum type.</summary>
    private static class Table<T> where T : struct, Enum
    {
        /// <summary>Each member and its wire name, in the order the enum declares them.</summary>
        public static readonly IReadOnlyList<(T Member, string Wire)> Members =
        [
            .. Enum.GetValues<T>().Select(member => (member,
                FieldOf(member).GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ??
                member.ToString().ToLowerInvariant()))
        ];

        /// <summary>Each other name a member declares, with the member it means.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, T>> Aliases =
        [
            .. Enum.GetValues<T>().SelectMany(member => FieldOf(member).GetCustomAttributes<SettingAliasAttribute>()
                .Select(alias => KeyValuePair.Create(alias.Alias, member)))
        ];

        /// <summary>The field that declares the member.</summary>
        private static FieldInfo FieldOf(T member) => typeof(T).GetField(member.ToString())!;
    }
}
