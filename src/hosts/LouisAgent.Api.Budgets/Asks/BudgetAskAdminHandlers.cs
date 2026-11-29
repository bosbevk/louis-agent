using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Messages;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Endpoints;
using LouisAgent.Api.Sessions.Facts;
using LouisAgent.Composition.Messages;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AnswerAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.NoContent,
    Microsoft.AspNetCore.Http.HttpResults.NotFound,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Budgets.Asks;

/// <summary>
/// The admin's ask routes (F7.3), behind the admin key: the asks waiting for the site's owner, each with what its
/// chat spent, and approving one, which gives the chat one more of the budget's limit, or refusing it. An ask is
/// answered once. An ask of a chat that is gone is left out and dropped, as Louis picked: an unanswered ask stays
/// until its chat is gone.
/// </summary>
/// <remarks>
/// Guard clauses, each refusal its own early answer, the happy path last (ADR 0051). The chat's own routes are
/// <see cref="BudgetAskHandlers"/>; these are apart since they answer for every chat, behind another key.
/// </remarks>
/// <param name="check">The budgets' check, which says what a chat spent at a budget.</param>
/// <param name="asks">The chats' asks.</param>
/// <param name="chats">Whether a chat is still there, and its tags.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
internal sealed class BudgetAskAdminHandlers(BudgetCheck check, IBudgetAskStore asks, IChatFacts chats)
{
    /// <summary>
    /// The asks waiting for the owner, oldest first, each with what its chat spent; a gone chat's dropped.
    /// </summary>
    public async Task<JsonHttpResult<WaitingBudgetAsksReply>> WaitingAsync(CancellationToken cancellationToken)
    {
        var waiting = new List<WaitingBudgetAsk>();
        foreach (var ask in await asks.WaitingAsync(cancellationToken))
        {
            if (await FindChatOrDropAskAsync(ask.Session, ask.BudgetId, cancellationToken) is not { } chat) continue;

            var spent = await check.SpentByAsync(ask.BudgetId, chat.Session, chat.Tags);
            waiting.Add(new WaitingBudgetAsk(ask.Session, ask.BudgetId, ask.Grants, ask.AskedAt, spent));
        }

        return TypedResults.Json(new WaitingBudgetAsksReply(waiting), BudgetJson.Options);
    }

    /// <summary>Approves a waiting ask: the chat gets one more of the budget's limit, and may go on.</summary>
    public Task<AnswerAnswer> ApproveAsync(string session, string budget, CancellationToken cancellationToken) =>
        AnswerAsync(session, budget, ask => ask with
        {
            Answer = BudgetAskAnswer.Approved,
            Grants = ask.Grants + 1
        },
            cancellationToken);

    /// <summary>Refuses a waiting ask: the chat stays at its limit, its grants as they were.</summary>
    public Task<AnswerAnswer> RefuseAsync(string session, string budget, CancellationToken cancellationToken) =>
        AnswerAsync(session, budget, ask => ask with { Answer = BudgetAskAnswer.Refused }, cancellationToken);

    /// <summary>
    /// Answers the ask as given, once: not found for one nobody made or a gone chat's, refused for one already
    /// answered.
    /// </summary>
    private async Task<AnswerAnswer> AnswerAsync(string session, string budget, Func<BudgetAsk, BudgetAsk> answered,
        CancellationToken cancellationToken)
    {
        if (await asks.FindAsync(session, budget, cancellationToken) is not { } ask)
            return TypedResults.NotFound();
        if (await FindChatOrDropAskAsync(session, budget, cancellationToken) is null)
            return TypedResults.NotFound();
        if (ask.Answer != BudgetAskAnswer.Waiting)
            return ApiErrors.Conflict(MessageText.Format(BudgetMessage.AskNotWaiting));

        await asks.SaveAsync(answered(ask), cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>The ask's chat; none when it is gone, and then its ask is dropped.</summary>
    private async Task<ChatFacts?> FindChatOrDropAskAsync(string session, string budget,
        CancellationToken cancellationToken)
    {
        if (await chats.FindAsync(session, cancellationToken) is { } chat) return chat;

        await asks.DeleteAsync(session, budget, cancellationToken);
        return null;
    }
}
