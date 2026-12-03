using LouisAgent.Api.Sessions.Facts;
using LouisAgent.Api.Sessions.Owners;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Messages;
using LouisAgent.Api.Budgets.Messages.Holes;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Api.Endpoints;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Usage.Reports;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using ListAnswer =
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Budgets.Replies.BudgetsReply>;
using PutAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.NoContent,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using VisitorDayAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Budgets.Replies.VisitorBudgetReply>,
    Microsoft.AspNetCore.Http.HttpResults.NotFound>;

namespace LouisAgent.Api.Budgets;

/// <summary>
/// The budgets' routes, behind the admin key: every budget with what has been spent beside it, a budget added or
/// changed at its own address once every reason to refuse it has been asked, and a budget removed. And a visitor's own
/// day, read by the session the open door opened for them, with no key.
/// </summary>
/// <remarks>
/// Guard clauses (ADR 0051), each refusal its own early answer in words; the happy path last. The budget names its own
/// problems (<c>Budget.FindProblems</c>, Fowler's Notification), all at once, and this words them for the answer.
/// </remarks>
/// <param name="store">Where the budgets are kept.</param>
/// <param name="check">The check the turns ask, told to read the budgets again after each change.</param>
/// <param name="ledgerFolder">The host's log folder, where the ledger is; none when the host keeps no ledger.</param>
/// <param name="door">
/// The open door: its salt, which a budget for each visitor needs, and the visitor each session it opened counts for.
/// </param>
/// <param name="clock">Today, in UTC.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
internal sealed class BudgetHandlers(
    IBudgetStore store,
    BudgetCheck check,
    string? ledgerFolder,
    OpenDoor door,
    IChatFacts chats,
    TimeProvider clock)
{
    /// <summary>
    /// A visitor's own day, by the session the door opened for them: their day's limit and what they spent; not found
    /// for a session the door didn't open, which is no visitor's, or one that isn't the caller's.
    /// </summary>
    public async Task<VisitorDayAnswer> VisitorDayAsync(string id, HttpContext http,
        CancellationToken cancellationToken)
    {
        if (await chats.FindAsync(id, SessionCaller.Of(http), cancellationToken) is null)
            return TypedResults.NotFound();
        if (door.VisitorTagOfSession(id) is not { } tag)
            return TypedResults.NotFound();

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var ledger = UsageReport.ReadMonth(ledgerFolder, today);
        var reply = BudgetUse.OfVisitor(today, ledger, tag, await store.ListAsync());
        return TypedResults.Json(reply, BudgetJson.Options);
    }

    /// <summary>Every budget, and what has been spent today and this month.</summary>
    public async Task<ListAnswer> ListAsync()
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var use = BudgetUse.Of(today, UsageReport.ReadMonth(ledgerFolder, today));
        var reply = new BudgetsReply(await store.ListAsync(), use, check.Today(), check.TodaySince(), check.Counted);
        return TypedResults.Json(reply, BudgetJson.Options);
    }

    /// <summary>Adds or changes the budget at this address, once every reason to refuse it has been asked.</summary>
    public async Task<PutAnswer> PutAsync(string id, HttpRequest body)
    {
        if (await BudgetOf(body) is not { } budget)
            return ApiErrors.BadRequest(MessageText.Format(BudgetMessage.BudgetNotRead));
        if (budget.Id != id)
        {
            var elsewhere = new IdNotTheAddressHoles(budget.Id, id);
            return ApiErrors.BadRequest(MessageText.Format(BudgetMessage.IdNotTheAddress, elsewhere));
        }

        if (budget.FindProblems() is { Count: > 0 } problems)
            return ApiErrors.BadRequest(string.Join(" ", problems.Select(Worded)));
        if (budget.For == BudgetFor.EachVisitor && door.Options.VisitorSalt is null)
        {
            var salt = new NoVisitorSaltHoles(OpenDoorOptions.VisitorSaltKey);
            return ApiErrors.BadRequest(MessageText.Format(BudgetMessage.NoVisitorSalt, salt));
        }

        await store.SaveAsync(budget);
        await check.ReloadAsync();
        return TypedResults.NoContent();
    }

    /// <summary>Removes the budget at this address; one that isn't kept is no error.</summary>
    public async Task<NoContent> DeleteAsync(string id)
    {
        await store.DeleteAsync(id);
        await check.ReloadAsync();
        return TypedResults.NoContent();
    }

    /// <summary>The budget the body holds, read strictly; none when it isn't one.</summary>
    private static async Task<Budget?> BudgetOf(HttpRequest body)
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<Budget>(body.Body, BudgetJson.Options);
        }
        catch (JsonException)
        {
            // A field it doesn't know, one missing, a scope the list doesn't have: not a budget.
            return null;
        }
    }

    /// <summary>A problem the budget named, in the sentence an admin reads.</summary>
    private static string Worded(BudgetProblem problem) => MessageText.Format(problem switch
    {
        BudgetProblem.LimitNotPositive => BudgetMessage.LimitNotPositive,
        BudgetProblem.WarnOutOfRange => BudgetMessage.WarnOutOfRange,
        BudgetProblem.EachVisitorBeyondADay => BudgetMessage.EachVisitorBeyondADay,
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null)
    });
}
