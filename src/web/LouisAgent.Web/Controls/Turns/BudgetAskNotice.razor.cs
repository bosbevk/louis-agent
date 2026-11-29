using LouisAgent.Api.Contracts.Budgets.Asks;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Turns;

/// <summary>
/// Where a chat stopped at its spending limit stands (F7.3), under the turn that stopped: Go on when it may go on,
/// a quiet line while the site's owner hasn't answered, and the owner's no. It draws nothing when there is nothing to
/// ask. Laid out with Bootstrap's spacing and text classes, so it has no styles of its own.
/// </summary>
public partial class BudgetAskNotice
{
    /// <summary>Where the ask stands, as the chat last read it.</summary>
    [Parameter, EditorRequired]
    public BudgetAskState State { get; set; }

    /// <summary>What a tap on Go on does: the page's runner carries the answer on.</summary>
    [Parameter]
    public EventCallback OnGoOn { get; set; }
}
