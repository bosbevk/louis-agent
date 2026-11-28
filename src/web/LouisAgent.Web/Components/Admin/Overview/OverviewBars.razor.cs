using LouisAgent.Api.Contracts.Admin.Overview;
using LouisAgent.Web.Controls.Figures;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Components.Admin.Overview;

/// <summary>
/// The month's talks split by one thing on the admin's overview (F127.8), the part of the site or who answered: a bar
/// each, as long as its share of the largest.
/// </summary>
public partial class OverviewBars
{
    /// <summary>What the bars split by.</summary>
    [Parameter, EditorRequired]
    public string Title { get; set; } = "";

    /// <summary>The bars, the most first, as the reply sends them.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<OverviewBar> Bars { get; set; } = [];

    /// <summary>The bars as the framework's bar list draws them.</summary>
    private IReadOnlyList<BarItem> Items => [.. Bars.Select(bar => new BarItem(bar.Name, bar.Talks))];
}
