using System.Reflection;

namespace LouisAgent.Abstractions.Testing.Messages;

/// <summary>
/// The one walk over message enums that the checks share: every member each enum declares, and the groups of
/// members that share a value. Duplicate Code is what it stops, since each check used to read the members its own way.
/// </summary>
internal static class MessageMembers
{
    /// <summary>Every member each of the enums declares, one for each name, shared values included.</summary>
    public static IReadOnlyList<MessageMember> List(IEnumerable<Type> messageEnums) =>
        messageEnums
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(field => new MessageMember(field)).ToList();

    /// <summary>Each group of two or more members of one enum that stand for the same value.</summary>
    public static IReadOnlyList<IReadOnlyList<MessageMember>> ListSharingAValue(IEnumerable<MessageMember> members) =>
        members.GroupBy(member => (member.Field.DeclaringType, member.Value))
            .Where(group => group.Count() > 1)
            .Select(group => (IReadOnlyList<MessageMember>)group.ToList()).ToList();
}
