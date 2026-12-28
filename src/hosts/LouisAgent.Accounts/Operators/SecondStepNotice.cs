using LouisAgent.Abstractions.Logging;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Operators;
using LouisAgent.Choices;

namespace LouisAgent.Accounts.Operators;

/// <summary>The line in the log that says something was done to an operator's second step.</summary>
internal static class SecondStepNotice
{
    /// <summary>Warns of the change by the account's id: no code, no key and no address is in it.</summary>
    public static void LogSecondStep(this ILogger log, string account, SecondStepChange change)
    {
        var told = new OperatorSecondStepHoles(account, change.Wire());
        log.Log(LogLevel.Warning, AccountLogMessage.OperatorSecondStep, told, tag: "ACCOUNTS");
    }
}
