using System.Net.Http.Json;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;

namespace LouisAgent.Web.Api.Budgets;

/// <summary>
/// A chat's own calls to the site's budgets, by its session: the visitor's day (F7.1), where the chat's ask to go on
/// past a budget stands, and asking to go on (F7.3). Each is only shown or tried, never needed, so a site that keeps
/// no budgets, or an API out of reach, gives none, and the chat carries on as it was.
/// </summary>
/// <remarks>
/// A client of one area of the API over <see cref="AgentApi"/>, as the evals' client is, so the general client keeps
/// to sessions, files and the stream, and the budgets' calls stay together.
/// </remarks>
/// <param name="api">The API client every call goes through, with its key and its errors.</param>
public sealed class BudgetApi(AgentApi api)
{
    /// <summary>
    /// A visitor's day by their session: what they spent today and their limit; none where the site keeps no
    /// budgets, the session is no visitor's, or the API can't be reached.
    /// </summary>
    public async Task<VisitorBudgetReply?> GetVisitorDayAsync(string sessionId)
    {
        try
        {
            return await api.GetAsync<VisitorBudgetReply>($"{SessionOf(sessionId)}/budget", BudgetJson.Options);
        }
        catch (Exception ex) when (ex is AgentApiException or HttpRequestException)
        {
            return null;
        }
    }

    /// <summary>
    /// Where a chat's ask to go on past its budget stands; none where the site keeps no budgets or the API can't be
    /// reached, so the chat simply tries again later.
    /// </summary>
    public async Task<BudgetAskState?> GetBudgetAskAsync(string sessionId, CancellationToken cancellationToken)
    {
        var asking = new HttpRequestMessage(HttpMethod.Get, $"{SessionOf(sessionId)}/budget/ask");
        try
        {
            using var response = await api.SendAsync(asking, cancellationToken: cancellationToken);
            var reply = await response.Content.ReadFromJsonAsync<BudgetAskReply>(BudgetJson.Options,
                cancellationToken);
            return reply?.State;
        }
        catch (Exception ex) when (ex is AgentApiException or HttpRequestException)
        {
            return null;
        }
    }

    /// <summary>
    /// Asks for the chat to go on past its ask budget: granted for the owner's own chat, allowed for a visitor's once
    /// the site's owner approved; false when it may not go on.
    /// </summary>
    public async Task<bool> GoOnAsync(string sessionId)
    {
        var goingOn = new HttpRequestMessage(HttpMethod.Post, $"{SessionOf(sessionId)}/budget/ask/go-on");
        try
        {
            using var _ = await api.SendAsync(goingOn);
            return true;
        }
        catch (Exception ex) when (ex is AgentApiException or HttpRequestException)
        {
            return false;
        }
    }

    /// <summary>The session's own address, its id escaped as it goes into the path.</summary>
    private static string SessionOf(string sessionId) => $"v1/sessions/{Uri.EscapeDataString(sessionId)}";
}
