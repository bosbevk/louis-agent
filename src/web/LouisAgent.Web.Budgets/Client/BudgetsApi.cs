using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Api;

namespace LouisAgent.Web.Budgets.Client;

/// <summary>
/// Reads the budget routes for the page and calls them: the budgets with what was spent, a budget saved, a budget
/// removed. It reads and writes with the budgets' own JSON options, strict as every reader of ours.
/// </summary>
/// <remarks>
/// A thin client over the site's API client, as the evals' is. A save the API refuses answers its reason word for
/// word, since the page shows it; a refused key, or a host that can't be reached, is left to the API client's own
/// exception, which every admin page turns into the key box or a plain line.
/// </remarks>
/// <param name="api">The site's API client, with the admin's key.</param>
public sealed class BudgetsApi(AgentApi api)
{
    /// <summary>The budgets, and what was spent today and this month.</summary>
    public Task<BudgetsReply> ListAsync() => api.GetAsync<BudgetsReply>(BudgetAddress.BudgetsRoute, BudgetJson.Options);

    /// <summary>Saves a budget at its own address; none when it was kept, else the API's reason.</summary>
    public async Task<string?> SaveAsync(Budget budget)
    {
        using var put = new HttpRequestMessage(HttpMethod.Put, BudgetAddress.RouteOf(budget.Id));
        put.Content = JsonContent.Create(budget, options: BudgetJson.Options);
        try
        {
            using var _ = await api.SendAsync(put);
            return null;
        }
        catch (AgentApiException refused) when (refused.Status == HttpStatusCode.BadRequest)
        {
            return refused.Message;
        }
    }

    /// <summary>Removes the budget with this id.</summary>
    public async Task RemoveAsync(string id)
    {
        using var delete = new HttpRequestMessage(HttpMethod.Delete, BudgetAddress.RouteOf(id));
        using var _ = await api.SendAsync(delete);
    }

    /// <summary>The chats' asks waiting for the owner, oldest first, each with what its chat spent (F7.3).</summary>
    public async Task<IReadOnlyList<WaitingBudgetAsk>> WaitingAsync() =>
        (await api.GetAsync<WaitingBudgetAsksReply>(BudgetAddress.AsksRoute, BudgetJson.Options)).Asks;

    /// <summary>Approves the ask: its chat gets one more of the budget's limit, and may go on.</summary>
    public Task ApproveAsync(WaitingBudgetAsk ask) => AnswerAsync(ask, Approve);

    /// <summary>Refuses the ask: its chat stays at its limit.</summary>
    public Task RefuseAsync(WaitingBudgetAsk ask) => AnswerAsync(ask, Refuse);

    /// <summary>The last word of an approval's route.</summary>
    private const string Approve = "approve";

    /// <summary>The last word of a refusal's route.</summary>
    private const string Refuse = "refuse";

    /// <summary>
    /// Answers the ask at its route; one answered already or gone is left to the API client's exception, and the
    /// page reads the asks again either way.
    /// </summary>
    private async Task AnswerAsync(WaitingBudgetAsk ask, string answer)
    {
        using var post = new HttpRequestMessage(HttpMethod.Post, BudgetAddress.AnswerRouteOf(ask, answer));
        using var _ = await api.SendAsync(post);
    }
}
