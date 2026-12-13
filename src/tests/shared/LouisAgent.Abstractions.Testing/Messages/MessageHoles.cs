using System.Reflection;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Abstractions.Testing.Messages;

/// <summary>
/// Holds message members to their holes (ADR 0119): a <c>[Holes]</c> record must match its template, and a template
/// with holes must name a record. A member with no text is left to the check for absent texts, and the enums are
/// the ones core's tests and each pack's hold themselves to.
/// </summary>
public static class MessageHoles
{
    /// <summary>
    /// The members of <paramref name="messageEnums"/> whose holes record and template disagree, one line each.
    /// </summary>
    public static IReadOnlyList<string> FindProblems(IEnumerable<Type> messageEnums) =>
        ListMembersWithText(messageEnums).Select(FindProblem).OfType<string>().ToList();

    /// <summary>
    /// The members of <paramref name="messageEnums"/> whose template has holes but names no holes record.
    /// </summary>
    public static IReadOnlyList<string> FindMissing(IEnumerable<Type> messageEnums) =>
        ListMembersWithText(messageEnums)
            .Where(member => MessageText.Holes(member.Text!).Count > 0)
            .Where(member => member.Holes is null)
            .Select(member => member.Name).ToList();

    /// <summary>Every member of the enums that has a <c>[Description]</c>, since only those have a template.</summary>
    private static IEnumerable<MessageMember> ListMembersWithText(IEnumerable<Type> messageEnums) =>
        MessageMembers.List(messageEnums).Where(member => member.Text is not null);

    /// <summary>
    /// One member's problem: its record's properties aren't its template's holes; none without a record.
    /// </summary>
    private static string? FindProblem(MessageMember member)
    {
        var holes = member.Holes;
        if (holes is null) return null;

        var wanted = MessageText.Holes(member.Text!).Distinct().Order().ToList();
        var given = holes.Record.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name).Order().ToList();
        if (wanted.SequenceEqual(given)) return null;

        var wantedNames = string.Join(", ", wanted);
        var givenNames = string.Join(", ", given);
        return $"{member.Name}: the template's holes are {wantedNames}; {holes.Record.Name} has {givenNames}";
    }
}
