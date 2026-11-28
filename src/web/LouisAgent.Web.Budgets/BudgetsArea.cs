using LouisAgent.Web.Budgets.Admin;
using LouisAgent.Web.Budgets.Client;
using LouisAgent.Web.Components.Areas;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Web.Budgets;

/// <summary>
/// How a site takes the budgets page: one word among its areas, <c>.Budgets()</c>, gives the router the page, the
/// services the client, the admin's sidebar its link and its home a card. A site that names no budgets ships none of
/// it, as a site that maps no budget routes on its API runs none.
/// </summary>
/// <remarks>The repo's own area, as the evals are (ADR 0084, ADR 0120).</remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
public static class BudgetsArea
{
    /// <summary>The budgets page, named among the site's areas.</summary>
    public static SiteAreasBuilder Budgets(this SiteAreasBuilder areas) =>
        areas.Add(new SiteArea("budgets", services => services.TryAddScoped<BudgetsApi>(), [BudgetsLibrary.Assembly],
            AdminLinks: typeof(BudgetsLinks), AdminCard: typeof(BudgetsCard)));
}
