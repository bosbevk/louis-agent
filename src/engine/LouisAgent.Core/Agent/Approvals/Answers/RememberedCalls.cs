using System.Runtime.CompilerServices;
using LouisAgent.Core.Agent.Turns;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers;

/// <summary>
/// A turn whose requests for calls the person approved for this chat are the engine's to answer: such a request is
/// held back from the stream and answered as approved, and when nothing else waits the turn goes on by itself, in the
/// same stream. The turns that go on by themselves count against the message's tool-round limit; once it is spent, a
/// remembered call is shown to the person like any other, so a model repeating it can't run on unseen.
/// </summary>
/// <remarks>
/// Decorator over the turn's stream: the turn itself is the same, its history kept whole, and only what the person is
/// shown, and whether the stream goes on, change. A round is a run of call updates the model sent at once, so several
/// calls in one round count once, and a turn the engine went on with counts like any other.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/decorator">Refactoring.Guru: Decorator</seealso>
internal static class RememberedCalls
{
    /// <summary>The turn, then each turn it goes on with by itself, streamed as one.</summary>
    /// <param name="turn">The turn the person's words or answers started.</param>
    /// <param name="goOn">The turn the kept answers send, once none waits.</param>
    /// <param name="toolRounds">The message's tool-round limit, the turns going on by themselves counted in it.</param>
    public static async IAsyncEnumerable<ChatResponseUpdate> AnsweredAsync(Conversation chat,
        Func<IAsyncEnumerable<ChatResponseUpdate>> turn, Func<IAsyncEnumerable<ChatResponseUpdate>> goOn,
        int toolRounds, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        int rounds = 0;
        var next = turn;
        while (true)
        {
            bool heldBack = false;
            bool inRound = false;
            await foreach (var update in next().WithCancellation(cancellationToken))
            {
                bool calls =
                    update.Contents.Any(content => content is FunctionCallContent or ToolApprovalRequestContent);
                if (calls && !inRound) rounds++;
                inRound = calls;

                // Within the limit, a remembered request is the engine's to answer, and the person isn't shown it.
                var shown = rounds <= toolRounds ? WithoutRemembered(update, chat) : update;
                heldBack |= shown.Contents.Count < update.Contents.Count;
                if (shown.Contents.Count > 0 || update.Contents.Count == 0) yield return shown;
            }

            if (!heldBack) yield break;
            chat.Answers.AnswerRemembered(chat.Messages);
            // A request the person must answer still waits, so the turn waits for them.
            if (!chat.ApprovalsAnswered) yield break;
            next = goOn;
        }
    }

    /// <summary>The update without the requests for calls approved for this chat.</summary>
    private static ChatResponseUpdate WithoutRemembered(ChatResponseUpdate update, Conversation chat)
    {
        var kept = update.Contents
            .Where(content => content is not ToolApprovalRequestContent request || !chat.Answers.Remembers(request))
            .ToList();
        if (kept.Count == update.Contents.Count) return update;

        var shown = update.Clone();
        shown.Contents = kept;
        return shown;
    }
}
