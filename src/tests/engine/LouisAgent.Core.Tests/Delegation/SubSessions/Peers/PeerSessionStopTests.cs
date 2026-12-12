using System.Net;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using Microsoft.Extensions.Time.Testing;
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

    /// <summary>How long a test waits in real time for what the fake clock should already have ended.</summary>
    private static readonly TimeSpan RealWait = TimeSpan.FromSeconds(10);

    /// <summary>A peer that refuses the create as the turn is stopped.</summary>
    private sealed class RefusedWhileStopping(CancellationTokenSource stop) : HttpMessageHandler
    {
        /// <summary>Stops the turn, then answers the create with a refusal.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await stop.CancelAsync();
            return Json(HttpStatusCode.ServiceUnavailable, """{"error":{"message":"busy"}}""");
        }
    }

    /// <summary>A peer that makes the child as the turn is stopped, then never answers the delete.</summary>
    private sealed class HungDelete(CancellationTokenSource stop) : HttpMessageHandler
    {
        /// <summary>Set once the delete has reached the peer.</summary>
        public TaskCompletionSource Deleting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Answers the create after stopping the turn, and holds the delete until its token ends it.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method != HttpMethod.Delete)
            {
                await stop.CancelAsync();
                return Json(HttpStatusCode.Created, """{"session_id":"sess_child"}""");
            }

            Deleting.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    /// <summary>A peer that takes the create and never answers it, until the call gives up.</summary>
    private sealed class HungCreate : HttpMessageHandler
    {
        /// <summary>The id that must be sent to cancellation when no session id came back.</summary>
        public string? Operation { get; private set; }

        /// <summary>The cleanup request waits for a peer which gives no response.</summary>
        public TaskCompletionSource<string> Cancelling { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Set once the create has reached the peer.</summary>
        public TaskCompletionSource Creating { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Holds the create until its token ends it.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Delete)
            {
                Cancelling.TrySetResult(request.RequestUri!.AbsolutePath);
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            Operation = request.Headers.GetValues(
                LouisAgent.SessionStream.Wire.Requests.CreateSessionRequest.OperationHeader).Single();
            Creating.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }
    }

    /// <summary>The child is deleted, though the turn was stopped before the peer answered the create.</summary>
    [Test]
    public async Task AStopDuringTheCreate_StillDeletesTheChild()
    {
        using var stop = new CancellationTokenSource();
        var handler = new StoppedWhileCreating(stop);
        var testprod = new FakeIdentity("testprod", voice: "testprod/voice-en");
        var tools = new AskAgentTools(FakePeer.Peers, [Guide, testprod], "the-key", new DelegationLimits(),
            http: new HttpClient(handler), pairs: TestPairs.Host);

        using (TurnIdentity.Use(TurnIdentity.Of(Guide)))
            Assert.CatchAsync<OperationCanceledException>(() =>
                tools.AskAgent("testprod", "Find the price.", TestPairs.Model, TestPairs.Effort,
                    cancellationToken: stop.Token));

        Assert.That(handler.Deleted, Is.True);
    }

    /// <summary>A stop during a create the peer then refuses ends the call as a stop, not as the refusal.</summary>
    [Test]
    public void AStopDuringARefusedCreate_EndsAsAStop()
    {
        using var stop = new CancellationTokenSource();
        var testprod = new FakeIdentity("testprod", voice: "testprod/voice-en");
        var tools = new AskAgentTools(FakePeer.Peers, [Guide, testprod], "the-key", new DelegationLimits(),
            http: new HttpClient(new RefusedWhileStopping(stop)), pairs: TestPairs.Host);

        using (TurnIdentity.Use(TurnIdentity.Of(Guide)))
            Assert.CatchAsync<OperationCanceledException>(() =>
                tools.AskAgent("testprod", "Find the price.", TestPairs.Model, TestPairs.Effort,
                    cancellationToken: stop.Token));
    }

    /// <summary>A stop while the peer never answers the create ends the call once the grace is up.</summary>
    [Test]
    public async Task AStopDuringAHungCreate_GivesUpAfterTheGrace()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        using var stop = new CancellationTokenSource();
        var handler = new HungCreate();
        var testprod = new FakeIdentity("testprod", voice: "testprod/voice-en");
        var tools = new AskAgentTools(FakePeer.Peers, [Guide, testprod], "the-key", new DelegationLimits(),
            http: new HttpClient(handler), time: clock, pairs: TestPairs.Host);

        // The ask starts, and the peer takes the create and never answers it.
        Task<string> asking;
        using (TurnIdentity.Use(TurnIdentity.Of(Guide)))
            asking = tools.AskAgent("testprod", "Find the price.", TestPairs.Model, TestPairs.Effort,
                cancellationToken: stop.Token);
        await handler.Creating.Task.WaitAsync(RealWait);

        // The stop, then the grace passes on the clock; a real wait bounds the test if the call doesn't end.
        await stop.CancelAsync();
        clock.Advance(PeerSession.CreateGraceAfterStop);
        string cancellationPath = await handler.Cancelling.Task.WaitAsync(RealWait);
        Assert.That(cancellationPath, Is.EqualTo($"/v1/sessions/operations/{handler.Operation}"));
        clock.Advance(PeerSession.DeleteWithin);

        Assert.CatchAsync<OperationCanceledException>(() => asking.WaitAsync(RealWait));
    }

    /// <summary>A stopped call whose peer never answers the child's delete ends once the delete's time is up.</summary>
    [Test]
    public async Task AStopWhosePeerNeverAnswersTheDelete_EndsOnceTheDeleteGivesUp()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        using var stop = new CancellationTokenSource();
        var handler = new HungDelete(stop);
        var testprod = new FakeIdentity("testprod", voice: "testprod/voice-en");
        var tools = new AskAgentTools(FakePeer.Peers, [Guide, testprod], "the-key", new DelegationLimits(),
            http: new HttpClient(handler), time: clock, pairs: TestPairs.Host);

        // The peer makes the child as the turn is stopped, then never answers the delete.
        Task<string> asking;
        using (TurnIdentity.Use(TurnIdentity.Of(Guide)))
            asking = tools.AskAgent("testprod", "Find the price.", TestPairs.Model, TestPairs.Effort,
                cancellationToken: stop.Token);
        await handler.Deleting.Task.WaitAsync(RealWait);

        // The delete's time passes on the clock; a real wait bounds the test if the call doesn't end.
        clock.Advance(PeerSession.DeleteWithin);

        Assert.CatchAsync<OperationCanceledException>(() => asking.WaitAsync(RealWait));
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
