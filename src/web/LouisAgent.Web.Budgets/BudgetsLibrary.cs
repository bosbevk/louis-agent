using System.Reflection;

namespace LouisAgent.Web.Budgets;

/// <summary>The library's assembly, which holds the budgets page a site's router is handed.</summary>
public static class BudgetsLibrary
{
    /// <summary>Where the budgets page is.</summary>
    public static readonly Assembly Assembly = typeof(BudgetsLibrary).Assembly;
}
