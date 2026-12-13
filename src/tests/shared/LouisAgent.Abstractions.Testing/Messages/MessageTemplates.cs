using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Abstractions.Testing.Messages;

/// <summary>
/// Holds message members to their templates (ADR 0009): each member has a text, and every brace in it belongs to a
/// named hole. Shared, so core's tests and each pack's hold their own message enums to it.
/// </summary>
public static class MessageTemplates
{
    private const string SharedValueReason = "a message is found by its value, so each needs a value of its own";

    /// <summary>
    /// The members of <paramref name="messageEnums"/> with no text of their own: none, an empty one, or one shared
    /// through a shared value. A member with a text of its own is never named, and one line names each group that
    /// shares a value.
    /// </summary>
    public static IReadOnlyList<string> FindAbsent(IEnumerable<Type> messageEnums)
    {
        var members = MessageMembers.List(messageEnums);
        var groups = MessageMembers.ListSharingAValue(members);
        var sharing = groups.SelectMany(group => group).ToHashSet();

        // A member in a shared group is named by its group's line, not once more on its own.
        var withNoText = members.Where(member => !sharing.Contains(member) && string.IsNullOrEmpty(member.Text))
            .Select(member => member.Name);
        var sharedValues = groups.Select(group => group.Select(member => member.Name))
            .Select(names => $"{string.Join(", ", names)} share one value: {SharedValueReason}");

        return withNoText.Concat(sharedValues).ToList();
    }

    /// <summary>
    /// The members of <paramref name="messageEnums"/> whose template has a brace that belongs to no named hole, one
    /// line each with the template.
    /// </summary>
    public static IReadOnlyList<string> FindMalformed(IEnumerable<Type> messageEnums) =>
        MessageMembers.List(messageEnums).Where(member => member.Text is not null)
            .Select(FindProblem).OfType<string>().ToList();

    /// <summary>One member's problem: a brace left once its named holes are taken out; none if it is clean.</summary>
    private static string? FindProblem(MessageMember member)
    {
        var template = member.Text!;
        if (!HasStrayBrace(template)) return null;

        return $"{member.Name}: \"{template}\"";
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
            var holeLength = MeasureHoleAt(template, at, holeTexts);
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
    private static int MeasureHoleAt(string template, int at, IEnumerable<string> holeTexts) =>
        holeTexts.Where(text => string.CompareOrdinal(template, at, text, 0, text.Length) == 0)
            .Select(text => text.Length).FirstOrDefault();
}
