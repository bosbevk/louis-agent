using System.Runtime.CompilerServices;
using System.Text.Json;
using LouisAgent.SessionStream;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Playing;
using LouisAgent.Web.Chats.Words;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.Extensions.Time.Testing;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Tests.Chats.Playing;

/// <summary>
/// One way to play a turn, whatever started it: the events played into the turn, its end told exactly once however
/// the stream ends, and a stream that fails or is cancelled leaving the turn saying so, never passing for whole.
/// </summary>
public class TurnPlayerTests
{
    /// <summary>A player over a fresh store, counting the ends it tells.</summary>
    private sealed class Harness
    {
        /// <summary>The ends told.</summary>
        public int Ended;

        /// <summary>The player under test.</summary>
        public readonly TurnPlayer Player;

        /// <summary>A player whose store and clock are the test's own.</summary>
        public Harness()
        {
            var text = new ChatText();
            var store = new ChatStore(new RecordingJSRuntime(), new ChatSettings());
            Player = new TurnPlayer(store, text, new ChatWords(text),
                new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero)), () => { },
                _ => { }, () => Ended++);
        }
    }

    /// <summary>A whole answer is played into the turn, and its end is told once, with nothing still playing.</summary>
    [Test]
    public async Task AWholeAnswer_IsPlayed_AndItsEndToldOnce()
    {
        var h = new Harness();
        var turn = new Turn();

        await h.Player.PlayAsync(AChat(), turn, Events(failAtTheEnd: false));

        Assert.Multiple(() =>
        {
            Assert.That(turn.Blocks.Single().Text, Is.EqualTo("Done."));
            Assert.That(turn.StopReason, Is.EqualTo("end_turn"));
            Assert.That(turn.Error, Is.Null);
            Assert.That(h.Ended, Is.EqualTo(1));
            Assert.That(h.Player.Playing, Is.False);
        });
    }

    /// <summary>
    /// A stream that fails, or is cancelled, part way leaves the turn saying so, never passing for whole, and its end
    /// is still told once.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AStreamThatFails_LeavesTheTurnSayingSo_AndItsEndToldOnce(bool cancelled)
    {
        var h = new Harness();
        var turn = new Turn();

        await h.Player.PlayAsync(AChat(), turn, Events(failAtTheEnd: true, cancelled));

        Assert.Multiple(() =>
        {
            Assert.That(turn.StopReason, Is.Null, "a failed stream passed for a whole answer");
            Assert.That(turn.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(h.Ended, Is.EqualTo(1));
            Assert.That(h.Player.Playing, Is.False);
        });
    }

    /// <summary>A text answer as the API streams it, ending as a turn does, or failing before its end.</summary>
    private static async IAsyncEnumerable<SessionEvent> Events(bool failAtTheEnd, bool cancelled = false,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        yield return Event("message_start", """{"message":{"toolsets":[]}}""");
        yield return Event("content_block_start", """{"index":0,"content_block":{"type":"text","text":""}}""");
        yield return Event("content_block_delta", """{"index":0,"delta":{"type":"text_delta","text":"Done."}}""");
        yield return Event("content_block_stop", """{"index":0}""");
        if (failAtTheEnd && cancelled) throw new OperationCanceledException(cancellationToken);
        if (failAtTheEnd) throw new HttpRequestException("the connection dropped");
        yield return Event("message_delta", """{"delta":{"stop_reason":"end_turn"}}""");
        yield return Event("message_stop", "{}");
    }

    /// <summary>A chat on a session, which the turn is played in.</summary>
    private static ChatModel AChat() => new() { SessionId = "sess_play" };

    /// <summary>One event of the stream, as the reader makes it.</summary>
    private static SessionEvent Event(string type, string data) =>
        SessionEvent.From(type, JsonDocument.Parse(data).RootElement.Clone());
}
