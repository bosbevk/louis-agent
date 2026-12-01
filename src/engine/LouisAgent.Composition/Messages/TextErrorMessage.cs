using System.ComponentModel;
using LouisAgent.Composition.Messages.Holes.Errors;

namespace LouisAgent.Composition.Messages;

/// <summary>What can go wrong filling in a message's template, or reading a log setting.</summary>
public enum TextErrorMessage
{
    [Description("{Message} needs a value for '{Hole}'.")]
    [Holes(typeof(MessageNeedsValueHoles))]
    MessageNeedsValue,

    [Description("{Message} has no [Description].")]
    [Holes(typeof(MessageHasNoTemplateHoles))]
    MessageHasNoTemplate,

    [Description("Unknown Agent:LogContent '{Value}'. Use {Supported}.")]
    [Holes(typeof(UnknownLogContentHoles))]
    UnknownLogContent,
}
