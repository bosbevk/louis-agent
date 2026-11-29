using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Web.Api.Budgets;

namespace LouisAgent.Web.Chats.Asks;

/// <summary>
/// A chat's asks to go on past its budget (F7.3): it checks quietly where a stopped turn's ask stands, the turn
/// redrawn with each answer, until a new turn starts; and it asks for the chat to go on, after which the stopped turn
/// no longer offers to.
/// </summary>
/// <remarks>
/// Apart from the chat's runner, which keeps a turn's life, so the runner holds the flow and this the asking: it is
/// told when a turn stops at an ask budget, and asked whether the chat may carry on.
/// </remarks>
/// <param name="budgets">The chat's calls to the site's budgets.</param>
/// <param name="clock">The time the checks are spaced by.</param>
/// <param name="changed">Tells the page to redraw.</param>
public sealed class ChatAsks(BudgetApi budgets, TimeProvider clock, Action changed)
{
    private CancellationTokenSource? _watching;

    /// <summary>Checks where the stopped turn's ask stands until it is answered, or until <see cref="Stop"/>.</summary>
    public void Watch(string session, Turn turn)
    {
        Stop();
        _watching = new CancellationTokenSource();
        var watch = new BudgetAskWatch(clock).WatchAsync(token => budgets.GetBudgetAskAsync(session, token), Seen,
            _watching.Token);
        // A watch a new turn ended is no failure, so it is let go quietly.
        _ = watch.ContinueWith(ended => _ = ended.Exception, TaskScheduler.Default);
        return;

        void Seen(BudgetAskState state)
        {
            turn.Ask = state;
            changed();
        }
    }

    /// <summary>Ends the check, when a new turn starts.</summary>
    public void Stop() => _watching?.Cancel();

    /// <summary>
    /// Asks for the chat to go on past its ask budget; when it may, the check ends and the stopped turn no longer
    /// offers to go on.
    /// </summary>
    public async Task<bool> GoOnAsync(string session, Turn stopped)
    {
        if (!await budgets.GoOnAsync(session)) return false;

        Stop();
        stopped.Ask = null;
        return true;
    }
}
