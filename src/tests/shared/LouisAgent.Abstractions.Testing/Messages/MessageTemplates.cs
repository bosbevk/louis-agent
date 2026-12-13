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
        if (!HasStrayBrace(template)) return null;

        return $"{SpellName(member)}: \"{template}\"";
    }

    /// <summary>
    /// Whether the template has a brace outside its named holes. It reads the text once from left to right, so a brace
    /// that only looks like a hole after another is taken out still counts.
    /// </summary>
    private static bool HasStrayBrace(string template)
    {
        var holeTexts = MessageText.Holes(template).Distinct().Select(hole => $"{{{hole}}}").ToList();

        var at = 0;
        while (at < template.Length)
        {
            var holeLength = LengthOfHoleAt(template, at, holeTexts);
            if (holeLength > 0)
            {
                // A whole named hole: step over it.
                at += holeLength;
                continue;
            }

            if (template[at] is '{' or '}') return true;

            at++;
        }

        return false;
    }

    /// <summary>How long the named hole starting at <paramref name="at"/> is; 0 when none starts there.</summary>
    private static int LengthOfHoleAt(string template, int at, IEnumerable<string> holeTexts) =>
        holeTexts.Where(text => string.CompareOrdinal(template, at, text, 0, text.Length) == 0)
            .Select(text => text.Length).FirstOrDefault();

    /// <summary>Every member of the enums.</summary>
    private static IEnumerable<Enum> ListMembers(IEnumerable<Type> messageEnums) =>
        messageEnums.SelectMany(type => Enum.GetValues(type).Cast<Enum>());

    /// <summary>The member's <c>[Description]</c> text; null when it has none.</summary>
    private static string? ReadText(Enum member) =>
        member.GetType().GetField(member.ToString())!.GetCustomAttribute<DescriptionAttribute>()?.Description;

    /// <summary>A member as a person reads it: <c>ToolMessage.FileNotFound</c>.</summary>
    private static string SpellName(Enum member) => $"{member.GetType().Name}.{member}";
}
