using System.Net;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using static LouisAgent.Core.Tests.Delegation.FakePeer;

namespace LouisAgent.Core.Tests.Delegation.SubSessions.Peers;

/// <summary>
/// A stop that lands while the peer is still making the child doesn't lose it: the child's id is read, and the child
/// is deleted, so the peer's idle timeout isn't the only thing that ends it.
/// </summary>
public class PeerSessionStopTests
{
    /// <summary>An asker that may ask testprod.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: "testprod/voice-en", calls: ["testprod"]);

    /// <summary>The child is deleted, though the turn was stopped before the peer answered the create.</summary>
    [Test]
    public async Task AStopDuringTheCreate_StillDeletesTheChild()
    {
        using var stop = new CancellationTokenSource();
        var handler = new StoppedWhileCreating(stop);
        var testprod = new FakeIdentity("testprod", voice: "testprod/voice-en");
        var tools = new AskAgentTools(FakePeer.Peers, [Guide, testprod], "the-key", new DelegationLimits(),
            http: new HttpClient(handler));

        using (TurnIdentity.Use(TurnIdentity.Of(Guide)))
            Assert.CatchAsync<OperationCanceledException>(() =>
                tools.AskAgent("testprod", "Find the price.", cancellationToken: stop.Token));

        Assert.That(handler.Deleted, Is.True);
    }

    /// <summary>
    /// A peer that makes the child, then is stopped before its answer goes out: the answer still goes, unless the
    /// call was sent with the stop.
    /// </summary>
    private sealed class StoppedWhileCreating(CancellationTokenSource stop) : HttpMessageHandler
    {
        /// <summary>Whether the child was deleted.</summary>
        public bool Deleted { get; private set; }

        /// <summary>Makes the child and stops the turn, answers nothing else, and notes a delete.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Delete)
            {
                Deleted = true;
                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            if (request.RequestUri!.AbsolutePath != "/v1/sessions")
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);

            // The child exists on the peer now; the stop lands before its answer is back.
            await stop.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return Json(HttpStatusCode.Created, """{"session_id":"sess_child"}""");
        }
    }
}
