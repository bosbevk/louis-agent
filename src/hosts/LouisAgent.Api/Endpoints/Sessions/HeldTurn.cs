using LouisAgent.Api.Sessions;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>
/// A turn a request began, over at the latest when that request is. A turn that breaks before its answer streams ends
/// too, so the chat takes the next message.
/// </summary>
/// <param name="session">The chat the turn is in.</param>
/// <param name="turn">The turn, as the chat handed it out.</param>
internal sealed class HeldTurn(AgentSession session, CancellationTokenSource turn) : IDisposable
{
    /// <summary>The request is over, and so is its turn.</summary>
    public void Dispose() => session.EndTurn(turn);
}
