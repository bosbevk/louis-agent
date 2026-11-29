using LouisAgent.Api.Contracts.Budgets.Asks;

namespace LouisAgent.Web.Budgets.Client;

/// <summary>
/// Every address the budgets page reads and goes to, in one place: the API's routes, and the page's own, where the
/// form for a new budget and for a kept one each have theirs (ADR 0107).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0107-every-section-has-an-address.md">ADR 0107: every section has an address</seealso>
public static class BudgetAddress
{
    /// <summary>The budgets, on the API.</summary>
    public const string BudgetsRoute = "v1/admin/budgets";

    /// <summary>The budgets page.</summary>
    public const string BudgetsPage = "/admin/budgets";

    /// <summary>The page with the form for a new budget.</summary>
    public const string NewPage = "/admin/budgets/new";

    /// <summary>The word in the page's address that opens the form for a new budget.</summary>
    public const string New = "new";

    /// <summary>The asks waiting for the owner, on the API (F7.3).</summary>
    public const string AsksRoute = $"{BudgetsRoute}/asks";

    /// <summary>A chat's ask answered at a budget, on the API: <c>approve</c> or <c>refuse</c> its last word.</summary>
    public static string AnswerRouteOf(WaitingBudgetAsk ask, string answer) =>
        $"{AsksRoute}/{Uri.EscapeDataString(ask.Session)}/{Uri.EscapeDataString(ask.BudgetId)}/{answer}";

    /// <summary>One budget, on the API.</summary>
    public static string RouteOf(string id) => $"{BudgetsRoute}/{Uri.EscapeDataString(id)}";

    /// <summary>The page with the form for a kept budget.</summary>
    public static string PageOf(string id) => $"{BudgetsPage}/{Uri.EscapeDataString(id)}";
}
