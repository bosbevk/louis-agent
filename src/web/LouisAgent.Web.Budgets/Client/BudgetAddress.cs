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

    /// <summary>One budget, on the API.</summary>
    public static string RouteOf(string id) => $"{BudgetsRoute}/{Uri.EscapeDataString(id)}";

    /// <summary>The page with the form for a kept budget.</summary>
    public static string PageOf(string id) => $"{BudgetsPage}/{Uri.EscapeDataString(id)}";
}
