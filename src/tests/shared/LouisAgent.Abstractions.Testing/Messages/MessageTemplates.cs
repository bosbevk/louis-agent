using System.Reflection;
using LouisAgent.Abstractions.Messages;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Abstractions.Testing.Messages;

/// <summary>
/// Holds message members to their templates (ADR 0009): each member has a text, and every brace in it belongs to a
/// named hole. Shared, so core's tests and each pack's hold their own message enums to it.
/// </summary>
public static class MessageTemplates
{
    /// <summary>
    /// The members of <paramref name="messageEnums"/> with no <c>[Description]</c>, or an empty one, one line each.
    /// </summary>
    public static IReadOnlyList<string> FindAbsent(IEnumerable<Type> messageEnums) =>
        ListMembers(messageEnums).Where(member => string.IsNullOrEmpty(ReadText(member))).Select(SpellName).ToList();

    /// <summary>
    /// The members of <paramref name="messageEnums"/> whose template has a brace that belongs to no named hole, one
    /// line each with the template. A member with no text is left to the check for absent texts.
    /// </summary>
    public static IReadOnlyList<string> FindMalformed(IEnumerable<Type> messageEnums) =>
        ListMembers(messageEnums).Where(member => ReadText(member) is not null)
            .Select(FindProblem).OfType<string>().ToList();

    /// <summary>One member's problem: a brace left once its named holes are taken out; none if it is clean.</summary>
    private static string? FindProblem(Enum member)
    {
        var template = MessageText.Template(member);
        var withoutHoles = MessageText.Holes(template)
            .Aggregate(template, (text, hole) => text.Replace($"{{{hole}}}", "", StringComparison.Ordinal));
        if (!withoutHoles.Contains('{') && !withoutHoles.Contains('}')) return null;

        return $"{SpellName(member)}: \"{template}\"";
    }

    /// <summary>Every member of the enums.</summary>
    private static IEnumerable<Enum> ListMembers(IEnumerable<Type> messageEnums) =>
        messageEnums.SelectMany(type => Enum.GetValues(type).Cast<Enum>());

    /// <summary>The member's <c>[Description]</c> text; null when it has none.</summary>
    private static string? ReadText(Enum member) =>
        member.GetType().GetField(member.ToString())!.GetCustomAttribute<DescriptionAttribute>()?.Description;

    /// <summary>A member as a person reads it: <c>ToolMessage.FileNotFound</c>.</summary>
    private static string SpellName(Enum member) => $"{member.GetType().Name}.{member}";
}
