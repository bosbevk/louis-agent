using System.ComponentModel;

namespace LouisAgent.Choices.Messages;

/// <summary>
/// This project's own texts, each a member with its template (ADR 0009); its own, since it references nothing and so
/// cannot use core's <c>MessageText</c>. <see cref="ChoiceText"/> fills the holes.
/// </summary>
public enum ChoiceMessage
{
    [Description("{Value} is not a member of {Enum}, so it has no wire name.")]
    ValueNotDefined,

    [Description("'{Value}' is not one of {Enum}'s choices: give its name, never a number.")]
    NotAChoice,
}
