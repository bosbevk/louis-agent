using LouisAgent.Core.Usage.Periods;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Usage.Sinks.Totals;

/// <summary>
/// Which chat asked which, so a subagent's request can count for every chat above it, and how much of a subagent's
/// cost each chat has been counted for already. Whoever holds it guards it.
/// </summary>
internal sealed class AskingChats
{
    private readonly Dictionary<string, CountedChat> _latest = [];
    private readonly Dictionary<string, decimal> _counted = [];

    /// <summary>
    /// The record's chat, then the chat that asked for it as its latest line has it, and so on up. It ends at a chat
    /// nobody asked, or below one this instance has no line of.
    /// </summary>
    public IReadOnlyList<CountedChat> ChainOf(UsageRecord record)
    {
        var asked = CountedChat.Of(record);
        if (asked.Session is { } session) _latest[session] = asked;

        List<CountedChat> chain = [asked];
        while (chain[^1].AskedBy is { } asking && _latest.TryGetValue(asking, out var above))
        {
            // A parent is what the caller said it is, so two chats may each name the other.
            if (chain.Any(link => link.Session == asking)) break;
            chain.Add(above);
        }

        return chain;
    }

    /// <summary>Keeps that these chats were counted for a subagent's cost, before their own roll-ups say it.</summary>
    public void CountFor(IEnumerable<CountedChat> chats, decimal cost)
    {
        foreach (var chat in chats)
            if (chat.Session is { } session)
                _counted[session] = _counted.GetValueOrDefault(session) + cost;
    }

    /// <summary>
    /// The part of a roll-up its chat wasn't counted for yet: none for a subagent that ran here, all of it for one on
    /// another instance.
    /// </summary>
    public decimal TakeUncounted(UsageRecord rollUp, decimal cost)
    {
        if (rollUp.Session is not { } session) return cost;

        decimal already = Math.Min(cost, _counted.GetValueOrDefault(session));
        _counted[session] = _counted.GetValueOrDefault(session) - already;
        return cost - already;
    }

    /// <summary>
    /// Starts the month this day is in: nothing is counted yet, and who asked whom is kept for a chat still open as
    /// the month turns. A chat with no line since the month before began is let go.
    /// </summary>
    public void StartMonth(DateOnly today)
    {
        _counted.Clear();

        var monthBefore = UsagePeriod.MonthOf(today.AddMonths(-1));
        foreach (string silent in _latest.Values.Where(chat => chat.LastLine < monthBefore.First)
                     .Select(chat => chat.Session).OfType<string>().ToList())
            _latest.Remove(silent);
    }
}
