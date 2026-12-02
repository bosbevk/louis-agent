using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Budgets.Messages.Holes;

namespace LouisAgent.Api.Budgets.Messages;

/// <summary>
/// The budgets' words: why a budget is refused, each of its problems in a sentence an admin can act on, and a stored
/// choice nobody knows (ADR 0009: a text is a member of a message enum, its <c>[Description]</c> a template with named
/// holes).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum BudgetMessage
{
    [Description("The budget '{Id}' is stored with '{Wire}', which no budget's choice is called.")]
    [Holes(typeof(UnknownStoredChoiceHoles))]
    UnknownStoredChoice,

    [Description("""
                 A budget is sent as JSON: its id, who it is for, what it covers, its limit in US dollars,
                 the fractions it warns at, and what it does at the limit.
                 """)]
    BudgetNotRead,

    [Description("The budget's id '{Id}' isn't the one in its address, '{Address}'.")]
    [Holes(typeof(IdNotTheAddressHoles))]
    IdNotTheAddress,

    [Description("A budget's limit is more than $0.")]
    LimitNotPositive,

    [Description("A budget warns at fractions above 0 and below 1, such as 0.8.")]
    WarnOutOfRange,

    [Description("A budget for each visitor covers a day, since a visitor is only known for a day.")]
    EachVisitorBeyondADay,

    [Description("""
                 A budget for each visitor needs {Setting}, the key a visitor's day tag is made with,
                 and this host has none.
                 """)]
    [Holes(typeof(NoVisitorSaltHoles))]
    NoVisitorSalt,

    [Description("The ask '{Id}' is stored with '{Wire}', which no ask's answer is called.")]
    [Holes(typeof(UnknownStoredAnswerHoles))]
    UnknownStoredAnswer,

    [Description("This chat hasn't reached a spending limit that asks, so there's nothing to go on from.")]
    NothingToGoOnFrom,

    [Description("The site's owner hasn't agreed to this chat going on.")]
    OwnerHasNotAgreed,

    [Description("This ask isn't waiting, so it has been answered already.")]
    AskNotWaiting,

    [Description("""
                 The budgets stop nothing on this host: it keeps no usage ledger,
                 since Agent:UsageLedger is off or Agent:LogDirectory isn't set, so nothing spent is counted.
                 """)]
    NoLedgerNothingStops
}
