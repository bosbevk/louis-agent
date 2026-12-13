using System.Reflection;
using LouisAgent.Abstractions.Messages;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Abstractions.Testing.Messages;

/// <summary>
/// One member of a message enum, read from the field it is declared as, where its own text and holes sit. A member
/// that shares another's value has a field of its own, so it has no text unless it carries one.
/// </summary>
/// <param name="Field">The public static field the enum declares for the member.</param>
internal sealed record MessageMember(FieldInfo Field)
{
    /// <summary>The member as a person reads it: <c>ToolMessage.FileNotFound</c>.</summary>
    public string Name => $"{Field.DeclaringType!.Name}.{Field.Name}";

    /// <summary>The member's own <c>[Description]</c> template; null when it has none.</summary>
    public string? Text => Field.GetCustomAttribute<DescriptionAttribute>()?.Description;

    /// <summary>The holes record the member names, if it names one.</summary>
    public HolesAttribute? Holes => Field.GetCustomAttribute<HolesAttribute>();

    /// <summary>The number the member stands for, which is what a message is found by.</summary>
    public object Value => Field.GetRawConstantValue()!;
}
