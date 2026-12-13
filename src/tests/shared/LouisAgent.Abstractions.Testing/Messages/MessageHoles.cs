using System.Reflection;
using LouisAgent.Abstractions.Messages;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Abstractions.Testing.Messages;

/// <summary>
/// Holds message members to their holes (ADR 0119): a <c>[Holes]</c> record must match its template, and a template
/// with holes must name a record. Shared, so core's tests and each pack's hold their own message enums to it.
/// </summary>
public static class MessageHoles
{
    /// <summary>
    /// The members of <paramref name="messageEnums"/> whose holes record and template disagree, one line each.
    /// A member with no text is left to the check for absent texts.
    /// </summary>
    public static IReadOnlyList<string> FindProblems(IEnumerable<Type> messageEnums) =>
        ListMembersWithText(messageEnums).Select(FindProblem).OfType<string>().ToList();

    /// <summary>
    /// The members of <paramref name="messageEnums"/> whose template has holes and that name no holes record, one
    /// line each. A member with no text is left to the check for absent texts.
    /// </summary>
    public static IReadOnlyList<string> FindMissing(IEnumerable<Type> messageEnums) =>
        ListMembersWithText(messageEnums)
            .Where(member => MessageText.Holes(MessageText.Template(member)).Count > 0)
            .Where(member => ReadHoles(member) is null)
            .Select(SpellName).ToList();

    /// <summary>Every member of the enums that has a <c>[Description]</c>, since only those have a template.</summary>
    private static IEnumerable<Enum> ListMembersWithText(IEnumerable<Type> messageEnums) =>
        messageEnums.SelectMany(type => Enum.GetValues(type).Cast<Enum>())
            .Where(member => FindField(member).GetCustomAttribute<DescriptionAttribute>() is not null);

    /// <summary>
    /// One member's problem: its record's properties aren't its template's holes; none without a record.
    /// </summary>
    private static string? FindProblem(Enum member)
    {
        var holes = ReadHoles(member);
        if (holes is null) return null;

        var wanted = MessageText.Holes(MessageText.Template(member)).Distinct().Order().ToList();
        var given = holes.Record.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name).Order().ToList();
        if (wanted.SequenceEqual(given)) return null;

        var wantedNames = string.Join(", ", wanted);
        var givenNames = string.Join(", ", given);
        return $"{SpellName(member)}: the template's holes are {wantedNames}; {holes.Record.Name} has {givenNames}";
    }

    /// <summary>The holes record the member names, if it names one.</summary>
    private static HolesAttribute? ReadHoles(Enum member) => FindField(member).GetCustomAttribute<HolesAttribute>();

    /// <summary>The field an enum member is declared as, where its attributes sit.</summary>
    private static FieldInfo FindField(Enum member) => member.GetType().GetField(member.ToString())!;

    /// <summary>A member as a person reads it: <c>ToolMessage.FileNotFound</c>.</summary>
    private static string SpellName(Enum member) => $"{member.GetType().Name}.{member}";
}
