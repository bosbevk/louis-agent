using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Messages;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Endpoints;
using LouisAgent.Api.Sessions.Facts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using GoOnAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.NoContent,
    Microsoft.AspNetCore.Http.HttpResults.NotFound,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using StateAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Budgets.Asks.BudgetAskReply>,
    Microsoft.AspNetCore.Http.HttpResults.NotFound>;

namespace LouisAgent.Api.Budgets.Asks;

/// <summary>
/// A chat's own ask routes (F7.3): where it stands at its ask budgets, and going on. The owner's own chat at an ask
/// budget goes on at its own word, which grants it one more of that budget's limit; a visitor's goes on once the
/// site's owner approved; a chat no ask budget stops has nothing to go on from, and one that is gone isn't found.
/// </summary>
/// <remarks>
/// Information Expert (GRASP): the check already knows which budget stops a chat, so the routes ask it, by the chat
/// alone, and nothing about the budget travels on the wire or in the address. Louis's pick (F7.3), over the budget's
/// id on the stream and in the route, and over one ask per chat. Going on grants only while a budget stops the chat,
/// so a second tap can't pile up grants. Guard clauses, each refusal its own early answer (ADR 0051).
/// </remarks>
/// <param name="check">The budgets' check, which says which ask budget stops a chat now.</param>
/// <param name="asks">The chats' asks.</param>
/// <param name="chats">What the API may say of a chat: whether it is there, whether it's a visitor's, its tags.</param>
/// <param name="clock">When a grant was given, in UTC.</param>
/// <seealso href="https://en.wikipedia.org/wiki/GRASP_(object-oriented_design)">GRASP: Information Expert</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
internal sealed class BudgetAskHandlers(
    BudgetCheck check,
    IBudgetAskStore asks,
    IChatFacts chats,
    TimeProvider clock)
{
    /// <summary>Where the chat stands at its ask budgets, for the chat that checks while it waits.</summary>
    public async Task<StateAnswer> StateAsync(string id, CancellationToken cancellationToken)
    {
        if (await chats.FindAsync(id, cancellationToken) is not { } chat)
            return TypedResults.NotFound();

        var reply = new BudgetAskReply(await StateOfAsync(chat, cancellationToken));
        return TypedResults.Json(reply, BudgetJson.Options);
    }

    /// <summary>
    /// Lets the chat go on past its ask budget: the owner's own grants itself one more of the limit, and a visitor's
    /// needs the owner's approval first.
    /// </summary>
    public async Task<GoOnAnswer> GoOnAsync(string id, CancellationToken cancellationToken)
    {
        if (await chats.FindAsync(id, cancellationToken) is not { } chat)
            return TypedResults.NotFound();

        var state = await StateOfAsync(chat, cancellationToken);
        if (state == BudgetAskState.None)
            return ApiErrors.Conflict(MessageText.Format(BudgetMessage.NothingToGoOnFrom));
        if (state != BudgetAskState.GoOn)
            return ApiErrors.Conflict(MessageText.Format(BudgetMessage.OwnerHasNotAgreed));

        // The owner's own chat is granted one more limit; a second tap at once finds the grants moved, and is refused.
        if (!chat.FromAVisitor && !await GrantAsync(chat, cancellationToken))
            return ApiErrors.Conflict(MessageText.Format(BudgetMessage.NothingToGoOnFrom));
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Where the chat stands: the owner's own at an ask budget may go on; a visitor's stopped one waits, or was
    /// refused, or was approved and may go on, even while still over its new limit, since the next turn then asks the
    /// owner again; a visitor's the owner approved may go on; any other has nothing to ask.
    /// </summary>
    private async Task<BudgetAskState> StateOfAsync(ChatFacts chat, CancellationToken cancellationToken)
    {
        var stopping = await check.StoppingAskAsync(chat.Session, chat.Tags, cancellationToken);
        if (stopping is not null && !chat.FromAVisitor) return BudgetAskState.GoOn;
        if (stopping is not null)
            return (await asks.FindAsync(chat.Session, stopping.Id, cancellationToken))?.Answer switch
            {
                BudgetAskAnswer.Refused => BudgetAskState.Refused,
                BudgetAskAnswer.Approved => BudgetAskState.GoOn,
                _ => BudgetAskState.Waiting
            };

        if (!chat.FromAVisitor) return BudgetAskState.None;
        return await IsApprovedAsync(chat.Session, cancellationToken) ? BudgetAskState.GoOn : BudgetAskState.None;
    }

    /// <summary>Whether the site's owner approved this chat at one of the ask budgets in force.</summary>
    private async Task<bool> IsApprovedAsync(string session, CancellationToken cancellationToken)
    {
        foreach (var budget in await check.AskBudgetsAsync())
        {
            var ask = await asks.FindAsync(session, budget.Id, cancellationToken);
            if (ask?.Answer == BudgetAskAnswer.Approved) return true;
        }

        return false;
    }

    /// <summary>
    /// Gives the owner's own chat one more of the limit of the ask budget that stops it, only while its grants are
    /// the ones read (FX273); false when nothing stops it any more or another grant came first.
    /// </summary>
    private async Task<bool> GrantAsync(ChatFacts chat, CancellationToken cancellationToken)
    {
        if (await check.StoppingAskAsync(chat.Session, chat.Tags, cancellationToken) is not { } budget) return false;

        var kept = await asks.FindAsync(chat.Session, budget.Id, cancellationToken);
        return await asks.TryGrantAsync(chat.Session, budget.Id, kept?.Grants ?? 0, clock.GetUtcNow(),
            cancellationToken);
    }
}
