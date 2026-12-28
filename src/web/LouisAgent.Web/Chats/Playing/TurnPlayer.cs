using System.Net;
using LouisAgent.SessionStream;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Words;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Chats.Playing;

/// <summary>
/// Plays a stream of a session's events into a turn, the same way whatever opened it, a message or the person's
/// answers: each event applied as it comes, the page redrawn at most every 50 ms, a stream that closed early or a
/// session that is gone said on the turn, and the chat saved and the turn's end told once, however the stream ends.
/// </summary>
/// <remarks>
/// Extract Class: a turn the person's answers send must be played exactly as a message's is, so the loop that plays
/// one has one home, and every way to start a turn calls it. It plays a turn; whether one may start is its caller's.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/extractClass.html">Fowler: Extract Class</seealso>
/// <param name="changed">Told when the page should redraw.</param>
/// <param name="toolCalled">Told of each tool call the moment it starts.</param>
/// <param name="ended">Told once when a turn has ended, however it ended.</param>
public sealed class TurnPlayer(
    ChatStore store,
    ChatText text,
    ChatWords words,
    TimeProvider clock,
    Action changed,
    Action<Block> toolCalled,
    Action ended)
{
    /// <summary>How often a streaming turn may redraw the page: smooth, and not on every token.</summary>
    private static readonly TimeSpan RedrawEvery = TimeSpan.FromMilliseconds(50);

    /// <summary>A turn is playing now.</summary>
    public bool Playing { get; private set; }

    /// <summary>Plays the events into the turn, already in the chat, then saves the chat.</summary>
    public async Task PlayAsync(Chat chat, Turn turn, IAsyncEnumerable<SessionEvent> events)
    {
        Playing = true;
        changed();

        var redraw = new RedrawThrottle(clock, RedrawEvery, changed);
        var started = clock.GetUtcNow();
        try
        {
            await foreach (var streamEvent in events)
            {
                // The requests the person's message wrote over sit on earlier turns, so the chat marks them.
                if (streamEvent is ApprovalsWrittenOver writtenOver)
                    ChatApprovals.WriteOver(chat, writtenOver.RequestIds);
                // A tool call is one new block the moment it starts; its result later changes that block, adding none.
                int blocks = turn.Blocks.Count;
                TurnStream.Apply(turn, streamEvent);
                if (turn.Blocks.Count > blocks && turn.Blocks[^1] is { Kind: BlockKind.Tool } call) toolCalled(call);
                redraw.Request();
            }

            // Every turn the API ends, a cancelled one too, says why it stopped; a stream that closed without it was
            // cut short, and says so with how long it ran, instead of passing for a whole answer.
            if (turn.StopReason is null && turn.Error is null)
                turn.Error = string.Format(text.AnswerCutShort, (int)(clock.GetUtcNow() - started).TotalSeconds);
        }
        catch (AgentApiException ex) when (ex.IsChoiceGone)
        {
            LetGo(chat, turn);
        }
        catch (AgentApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            chat.Ended = true;
            turn.Error = text.SessionGone;
        }
        catch (Exception ex)
        {
            turn.Error = words.Describe(ex);
            turn.Refusal = MessageRefusals.Of(ex);
        }
        finally
        {
            redraw.Stop();
            Playing = false;
            ended();
            await store.SaveAsync();
            changed();
        }
    }

    /// <summary>
    /// Forgets words that were for a home or company the person can't use any more, and leaves their chat, so the next
    /// page opens neither. A chat that held nothing else goes with them, since its title is those words.
    /// </summary>
    private void LetGo(Chat chat, Turn turn)
    {
        chat.Turns.Remove(turn);
        chat.LeftForANewOne = true;
        if (chat.Turns.Count == 0) store.Chats.Remove(chat);
    }
}
