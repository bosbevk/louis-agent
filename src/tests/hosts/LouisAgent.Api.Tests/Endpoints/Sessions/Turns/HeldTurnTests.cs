using System.Net.ServerSentEvents;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Sessions;
using LouisAgent.Api.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace LouisAgent.Api.Tests.Endpoints.Sessions.Turns;

/// <summary>A turn handed on to its stream is the stream's to end, and over with its response when none did.</summary>
public class HeldTurnTests
{
    /// <summary>
    /// A stream that never runs, as when the answer breaks before its first event, leaves the turn running only until
    /// the response is done.
    /// </summary>
    [Test]
    public async Task ATurnWhoseStreamNeverRan_IsOver_OnceItsResponseIs()
    {
        var session = Session();
        var response = new RespondingFeature();
        var http = new DefaultHttpContext();
        http.Features.Set<IHttpResponseFeature>(response);
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        using (var held = HeldTurn.For(http.Response, session, turn))
            held.Stream(AsyncEnumerable.Empty<SseItem<string>>());
        bool busyOnceTheRouteIsLeft = session.IsBusy;
        await response.CompleteAsync();

        Assert.That((busyOnceTheRouteIsLeft, session.IsBusy), Is.EqualTo((true, false)));
    }

    /// <summary>A session on an engine that never needs its model here.</summary>
    private static AgentSession Session()
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([]).WithAudit(InMemoryAuditSink.Shared).Build();
        return new AgentSession("sess_held", engine, [], 0, UsageTags.None,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
    }

    /// <summary>A response that is done when the test says, as a server says it after the last byte.</summary>
    private sealed class RespondingFeature : HttpResponseFeature
    {
        /// <summary>What waits for the response's end, the last one hung on it first.</summary>
        private readonly Stack<Func<Task>> _waiting = new();

        /// <summary>Keeps what waits for the response's end.</summary>
        public override void OnCompleted(Func<object, Task> callback, object state) =>
            _waiting.Push(() => callback(state));

        /// <summary>The response is done.</summary>
        public async Task CompleteAsync()
        {
            while (_waiting.TryPop(out var next)) await next();
        }
    }
}
