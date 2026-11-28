using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Widget.Bar.Talk;

/// <summary>
/// A visitor's day at the foot of the talk (F7.1): what they spent today, against their limit when the site sets one,
/// in the currency they picked, read by the talk's session once it has an answer and again after each; nothing where
/// the site keeps no budgets.
/// </summary>
/// <remarks>
/// Louis's pick "Foot of the talk panel", over a pill in the bar and over a line only near the limit: the visitor
/// finds every figure in one place. The web shows the live results (ADR 0042): it asks the API after each answer,
/// never adding up the turns itself.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0042-the-web-shows-the-live-results.md">ADR 0042: the web shows the live results</seealso>
public partial class TalkDay
{
    /// <summary>The talk's runner, whose session the day is read by.</summary>
    [Parameter, EditorRequired] public ChatRunner Runner { get; set; } = null!;

    /// <summary>The currency the visitor picked; the API's US dollars when none.</summary>
    [Parameter] public CurrencyChoice? Currency { get; set; }

    [Inject] private ChatText Text { get; set; } = null!;

    /// <summary>The visitor's day, as the API last said it; none before it answered, or where it has none.</summary>
    private VisitorBudgetReply? _day;

    /// <summary>The session and the answer the day was last asked after, so it is asked once per answer.</summary>
    private string? _askedAfter;

    /// <summary>Asks the API for the day once the talk has an answer, and again after each, never mid-answer.</summary>
    protected override async Task OnParametersSetAsync()
    {
        if (Runner.Streaming || Runner.Chat is not { SessionId: { Length: > 0 } session, Turns.Count: > 0 } chat)
            return;

        string after = $"{session}|{chat.Turns.Count}";
        if (after == _askedAfter) return;
        _askedAfter = after;
        _day = await Runner.ReadVisitorDayAsync();
    }

    /// <summary>The day in words; none until it is known what they spent.</summary>
    private string? Words => _day is { SpentUsd: { } spent }
        ? Text.Talk.TodaysUse(Money(spent), _day.LimitUsd is { } limit ? Money(limit) : null)
        : null;

    /// <summary>The share of their limit they spent; none with no limit.</summary>
    private decimal? Share => _day is { SpentUsd: { } spent, LimitUsd: > 0 and var limit } ? spent / limit : null;

    /// <summary>An amount in US dollars, in the visitor's currency.</summary>
    private string Money(decimal usd) => UsageFormat.Money(usd, "USD", Currency);
}
