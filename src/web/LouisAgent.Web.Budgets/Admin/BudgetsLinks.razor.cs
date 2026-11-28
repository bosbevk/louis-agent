using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;

namespace LouisAgent.Web.Budgets.Admin;

/// <summary>The budgets' link in the admin's sidebar, with the frame's coin for its icon.</summary>
public partial class BudgetsLinks
{
    private static string Title => BudgetsWords.Words[BudgetsPart.Title];
}
