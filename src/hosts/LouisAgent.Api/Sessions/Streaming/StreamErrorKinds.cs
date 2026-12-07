using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Turns;
using LouisAgent.Core.Agent.Turns.Ending;
using LouisAgent.Core.Llm.Failures;
using LouisAgent.Core.Llm.Replay;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.SessionStream;

namespace LouisAgent.Api.Sessions.Streaming;

/// <summary>
/// What a failed turn's error event says went wrong: its kind, and the words the client shows. A replay with no
/// recorded answer is a replay miss and keeps its own message; an account limit, one of the site's own budgets and an
/// answer missing its ending each have their kind and our words; anything else is the API's own failure, and the
/// person in the chat reads a plain sentence while the exception goes to the log.
/// </summary>
/// <remarks>
/// The one place the API turns an exception into what the stream says, so the stream's format only
/// writes what it is handed, and a new kind is one more arm here. The exception's own text never reaches a visitor:
/// it can name the provider, its SDK and a request id, which mean nothing to them and tell a stranger too much. Guard
/// clauses, one kind of failure each, from the top (ADR 0051).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
internal static class StreamErrorKinds
{
    /// <summary>How the time a limit lifts is written for the chat: the date and the hour, in UTC.</summary>
    private const string ResumesFormat = "yyyy-MM-dd HH:mm 'UTC'";

    /// <summary>The kind of failure this exception was, as the stream says it.</summary>
    public static StreamErrorKind Of(Exception error) => error switch
    {
        ModelReplayMissException => StreamErrorKind.ReplayMiss,
        AccountLimitException => StreamErrorKind.AccountLimit,
        BudgetReachedException { Reached.Asks: true } => StreamErrorKind.BudgetAsk,
        BudgetReachedException => StreamErrorKind.Budget,
        OwedToolMissingException => StreamErrorKind.EndingMissing,
        _ => StreamErrorKind.Api
    };

    /// <summary>
    /// What the chat shows for this failure: a replay miss says which answer was missing, for the eval runner; an
    /// account limit or a site's budget says, in our words, when the agent answers again, or that it won't here; a
    /// budget that asks says, in a visitor's chat, that the site's owner was asked, and in the owner's, that they can
    /// go on; an answer missing its ending says to ask again; anything else a sorry and a try again.
    /// </summary>
    /// <param name="error">What ended the turn.</param>
    /// <param name="inAVisitorsChat">Whether the chat is a visitor's, which the open door let in.</param>
    public static string MessageFor(Exception error, bool inAVisitorsChat = false)
    {
        if (error is ModelReplayMissException) return error.Message;
        if (error is BudgetReachedException { Reached.Asks: true })
            return MessageText.Format(inAVisitorsChat ? ApiUserText.BudgetAskedTheOwner : ApiUserText.BudgetGoOnHere);
        if (error is AccountLimitException { ResumesAt: { } resumes })
        {
            var until = new AccountLimitUntilHoles(Written(resumes));
            return MessageText.Format(ApiUserText.AccountLimitUntil, until);
        }

        if (error is AccountLimitException) return MessageText.Format(ApiUserText.AccountLimitUntilRaised);
        if (error is BudgetReachedException { Reached.OpensAt: { } opens })
        {
            var budgetUntil = new BudgetReachedUntilHoles(Written(opens));
            return MessageText.Format(ApiUserText.BudgetReachedUntil, budgetUntil);
        }

        if (error is BudgetReachedException) return MessageText.Format(ApiUserText.BudgetReachedInThisChat);
        if (error is OwedToolMissingException) return MessageText.Format(ApiUserText.EndingMissing);
        return MessageText.Format(ApiUserText.TurnFailed);
    }

    /// <summary>A time for the chat, as the date and the hour in UTC.</summary>
    private static string Written(DateTimeOffset at) =>
        at.UtcDateTime.ToString(ResumesFormat, CultureInfo.InvariantCulture);
}
