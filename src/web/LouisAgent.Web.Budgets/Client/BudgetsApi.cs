using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Contracts.Budgets;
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
}
