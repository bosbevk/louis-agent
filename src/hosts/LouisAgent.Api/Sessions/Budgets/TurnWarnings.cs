using System.Globalization;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Budgets;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Budgets;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Api.Sessions.Budgets;

/// <summary>
/// What a turn does with a budget's warning (F7.2): every one is written to the log for the admin, and one that is
/// the visitor's own, a chat's or their day's, is also said in their chat, in words that say which.
/// </summary>
internal static class TurnWarnings
{
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Api.Budgets");

    /// <summary>Writes the warning to the log, with the session it was given in.</summary>
    public static void Write(BudgetWarning warning, string session)
    {
        var passed = new BudgetPassedHoles(warning.BudgetId, PercentOf(warning), Dollars(warning.LimitUsd), session,
            Dollars(warning.SpentUsd));
        Log.Log(LogLevel.Information, ApiLogMessage.BudgetPassed, passed, tag: "API");
    }

    /// <summary>
    /// The words the chat shows: a day's budget speaks of today, a chat's of this chat.
    /// </summary>
    public static string WordsOf(BudgetWarning warning)
    {
        string percent = PercentOf(warning);
        if (warning.OpensAt is not null)
        {
            var today = new BudgetWarnedTodayHoles(percent);
            return MessageText.Format(ApiUserText.BudgetWarnedToday, today);
        }

        var inThisChat = new BudgetWarnedInThisChatHoles(percent);
        return MessageText.Format(ApiUserText.BudgetWarnedInThisChat, inThisChat);
    }

    /// <summary>The warning passed as a whole percent, such as 80.</summary>
    private static string PercentOf(BudgetWarning warning) =>
        (warning.Fraction * 100).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>
    /// An amount in US dollars, at least to the cent and down to the ledger's six decimals, so a small budget's line
    /// doesn't read $0.00; the same on every machine.
    /// </summary>
    private static string Dollars(decimal usd) => usd.ToString("0.00####", CultureInfo.InvariantCulture);
}
