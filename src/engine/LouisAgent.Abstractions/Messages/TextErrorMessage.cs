using System.ComponentModel;
using LouisAgent.Abstractions.Messages.Holes.Errors;

namespace LouisAgent.Abstractions.Messages;

/// <summary>What can go wrong filling in a message's template.</summary>
public enum TextErrorMessage
{
    [Description("{Message} needs a value for '{Hole}'.")]
    [Holes(typeof(MessageNeedsValueHoles))]
    MessageNeedsValue,

    [Description("{Message} has no [Description].")]
    [Holes(typeof(MessageHasNoTemplateHoles))]
    MessageHasNoTemplate,
}
