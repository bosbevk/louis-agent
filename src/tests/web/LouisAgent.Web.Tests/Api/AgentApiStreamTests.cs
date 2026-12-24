using System.IO.Pipelines;
using System.Net;
using System.Text;
using LouisAgent.SessionStream;
using LouisAgent.Web.Api;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Tests.Api;

/// <summary>
/// How a turn's stream reaches the client: each event as it arrives, and word once, before the first, when the server
/// already paced the answer's words (<c>Stream-Paced: on</c>), so the page leaves its own pacer off.
/// </summary>
public class AgentApiStreamTests
{
    /// <summary>A turn's first event, as the API writes it.</summary>
    private const string FirstEvent =
        """
        event: message_start
        data: {"type":"message_start","message":{"session_id":"sess_fixture","role":"assistant","toolsets":[],"session_role":null}}


        """;

    /// <summary>How long an event already sent may take to reach the caller before it counts as held back.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>How many times the client said the server paced one turn, answered with the header or without.</summary>
    private static async Task<int> CountPacedCallsAsync(bool paced)
    {
        var api = FixtureApi.Client(new ChatSettings(), out _, paced: paced);
        int told = 0;

        await foreach (var _ in api.StreamMessageAsync(FixtureApi.SessionId, "Hi", [],
                           onServerPaced: () => told++)) { }

        return told;
    }

    /// <summary>A paced answer is told once.</summary>
    [Test]
    public async Task APacedAnswer_IsToldOnce() =>
        Assert.That(await CountPacedCallsAsync(paced: true), Is.EqualTo(1));

    /// <summary>An answer without the header is not told at all.</summary>
    [Test]
    public async Task AnUnpacedAnswer_IsNotTold() =>
        Assert.That(await CountPacedCallsAsync(paced: false), Is.Zero);

    /// <summary>The first event is the caller's while the server is still writing the rest.</summary>
    [Test]
    public async Task AnEvent_ArrivesWhileTheStreamStaysOpen()
    {
        // A reply that has sent one event and not ended.
        var reply = new Pipe();
        await reply.Writer.WriteAsync(Encoding.UTF8.GetBytes(FirstEvent));
        using var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(reply.Reader.AsStream()),
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var api = new AgentApi(http, new ChatSettings());

        await using var events = api.StreamPostAsync("v1/turn", null, onServerPaced: null).GetAsyncEnumerator();
        var first = events.MoveNextAsync().AsTask();
        var done = await Task.WhenAny(first, Task.Delay(Patience));
        bool arrived = done == first;

        // Ending the reply lets a read that waited for all of it finish, so nothing is left running.
        await reply.Writer.CompleteAsync();
        bool read = await first;

        Assert.Multiple(() =>
        {
            Assert.That(arrived, Is.True, "The event was held back until the stream ended.");
            Assert.That(read, Is.True);
            Assert.That(events.Current, Is.Not.Null);
        });
    }
}
