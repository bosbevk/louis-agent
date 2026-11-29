using LouisAgent.Api.Contracts.Budgets.Asks;

namespace LouisAgent.Web.Chats.Asks;

/// <summary>
/// Checks quietly where a chat's ask to go on past its budget stands (F7.3, Louis's "chat checks quietly"): at once,
/// then every 15 seconds while it waits for the site's owner, for up to 15 minutes. Any other answer ends it, and a
/// read the API couldn't answer changes nothing shown and is tried again. After 15 minutes it stops checking; an
/// approval after that still lets the chat's next message go on, since the check on the server knows.
/// </summary>
/// <remarks>
/// Polling, on the clock it is given, rather than a pushed connection, as Louis picked: a waiting visitor needs no
/// open line to the server, and a test moves the clock on instead of waiting.
/// </remarks>
/// <param name="clock">The time the checks are spaced by.</param>
public sealed class BudgetAskWatch(TimeProvider clock)
{
    /// <summary>How often a waiting chat asks again.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(15);

    /// <summary>How long a waiting chat keeps asking.</summary>
    public static readonly TimeSpan For = TimeSpan.FromMinutes(15);

    /// <summary>Reads the ask until it is answered or 15 minutes pass, telling each answer it reads.</summary>
    /// <param name="read">Where the chat's ask stands now; none when the API couldn't say.</param>
    /// <param name="seen">What the chat shows for an answer read.</param>
    /// <param name="cancellationToken">Ends the watch, when the chat goes on or a new turn starts.</param>
    public async Task WatchAsync(Func<CancellationToken, Task<BudgetAskState?>> read, Action<BudgetAskState> seen,
        CancellationToken cancellationToken)
    {
        var until = clock.GetUtcNow() + For;
        while (true)
        {
            var state = await read(cancellationToken);
            if (state is { } known) seen(known);
            if (state is not (null or BudgetAskState.Waiting)) return;
            if (clock.GetUtcNow() >= until) return;

            await Task.Delay(Every, clock, cancellationToken);
        }
    }
}
