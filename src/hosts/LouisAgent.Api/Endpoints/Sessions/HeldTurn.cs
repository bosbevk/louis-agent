using System.Net.ServerSentEvents;
using LouisAgent.Api.Sessions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>
/// A turn a route began, over when the route is left without streaming it. So a turn that breaks before it streams is
/// over before its error goes out, and whoever has that error may send the next message.
/// </summary>
/// <remarks>
/// A scope guard: leaving the scope undoes what was begun in it, unless it was handed on first. A route has many ways
/// out between beginning a turn and streaming it, and each would have to remember to end the turn itself.
/// </remarks>
internal sealed class HeldTurn : IDisposable
{
    private readonly AgentSession _session;
    private readonly CancellationTokenSource _turn;

    /// <summary>The stream has the turn now, and ends it.</summary>
    private bool _handedOn;

    private HeldTurn(AgentSession session, CancellationTokenSource turn) => (_session, _turn) = (session, turn);

    /// <summary>Holds the turn for the route that answers with this response, whose end is the turn's at the latest.</summary>
    public static HeldTurn For(HttpResponse response, AgentSession session, CancellationTokenSource turn)
    {
        // The last safety, for a stream that never ran. It comes after the caller has the whole answer, too late for
        // an error's; a turn already over is left as it is.
        response.OnCompleted(() =>
        {
            session.EndTurn(turn);
            return Task.CompletedTask;
        });
        return new HeldTurn(session, turn);
    }

    /// <summary>Hands the turn on to the stream that ends it, and answers with that stream.</summary>
    public ServerSentEventsResult<string> Stream(IAsyncEnumerable<SseItem<string>> events)
    {
        _handedOn = true;
        return TypedResults.ServerSentEvents(events);
    }

    /// <summary>The route is left: the turn is over, unless its stream has it.</summary>
    public void Dispose()
    {
        if (!_handedOn) _session.EndTurn(_turn);
    }
}
