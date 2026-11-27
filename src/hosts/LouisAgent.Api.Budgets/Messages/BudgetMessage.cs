using System.ComponentModel;
using LouisAgent.Api.Budgets.Messages.Holes;
using LouisAgent.Composition.Messages;

namespace LouisAgent.Api.Budgets.Messages;

/// <summary>
/// The budgets' words (ADR 0009: a text is a member of a message enum, its <c>[Description]</c> a template with named
/// holes).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum BudgetMessage
{
    [Description("The budget '{Id}' is stored with '{Wire}', which no budget's choice is called.")]
    [Holes(typeof(UnknownStoredChoiceHoles))]
    UnknownStoredChoice
}
