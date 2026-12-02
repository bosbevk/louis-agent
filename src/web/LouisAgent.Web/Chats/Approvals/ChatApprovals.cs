using System.Net;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.Web.Api;
using LouisAgent.Web.Api.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Chats.Words;

namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// The chat's side of what the person decides the agent may do: an answer to a request for approval is sent and shown
/// on its request, which runs nothing, and the turn that goes on is the API's to stream once none waits and the
/// runner's to play; a decision about a skill the agent made is sent and shown on the skill. A refusal, a stale button
/// among them, is said in the app's words, and what it was for still waits.
/// </summary>
public sealed class ChatApprovals(ApprovalApi approvals, ChatWords words, TimeProvider clock) : IAsyncDisposable
{
    /// <summary>Sends the person's answer and shows it on the request; whether the turn may now go on.</summary>
    public async Task<DecisionSent> AnswerAsync(string sessionId, ApprovalAnswer answer)
    {
        try
        {
            var receipt = await approvals.AnswerAsync(sessionId, answer.Request.RequestId, answer.Choice);
            answer.Request.TakeAnswer(answer.Choice);
            return new DecisionSent(receipt.Outstanding == 0, Refusal: null);
        }
        catch (Exception ex)
        {
            return new DecisionSent(GoesOn: false, words.Describe(ex));
        }
    }

    /// <summary>Sends the person's decision about a skill and shows it on the skill; no turn goes on.</summary>
    public async Task<DecisionSent> DecideAsync(string sessionId, SkillAnswer answer)
    {
        try
        {
            await approvals.DecideAsync(sessionId, answer.Skill.Name, answer.Decision, answer.Skill.Hash);
            answer.Skill.Decision = answer.Decision;
            return new DecisionSent(GoesOn: false, Refusal: null);
        }
        catch (Exception ex)
        {
            return new DecisionSent(GoesOn: false, words.Describe(ex));
        }
    }

    /// <summary>
    /// Marks the requests the API says the person's new message wrote over, each by its id, an answered one too,
    /// and no other: the engine decides what a message cancels, and the chat shows it.
    /// </summary>
    public static void WriteOver(Chat chat, IReadOnlyList<string> requestIds)
    {
        var named = requestIds.ToHashSet(StringComparer.Ordinal);
        var writtenOver = chat.Turns.SelectMany(turn => turn.Approvals)
            .Where(request => named.Contains(request.RequestId));
        foreach (var request in writtenOver) request.State = ApprovalState.WrittenOver;
    }

    /// <summary>The events of the turn the answers send.</summary>
    public IAsyncEnumerable<SessionEvent> GoOn(string sessionId, Action onServerPaced) =>
        approvals.GoOnAsync(sessionId, onServerPaced);

    /// <summary>The asking going on now, if any, which a newer one or letting go stops.</summary>
    private CancellationTokenSource? _showing;

    /// <summary>
    /// Shows each of the chat's cards as the API holds its request, so the browser never keeps an answer of its own:
    /// one the API kept shows, and a set it waits on again shows its buttons again. While a turn keeps the API busy it
    /// asks again (<see cref="BusyBackoff"/>); a newer call, for this chat or another, or none, stops it, and so does
    /// letting go of the chat. A chat the API can say nothing about, or one with no cards, keeps its cards as they are.
    /// </summary>
    public async Task ShowAsTheApiHoldsAsync(Chat? chat)
    {
        // One at a time: the chat opened now stops any asking still going on for the one before.
        await StopAskingAsync();
        if (chat is null) return;
        var cards = chat.Turns.SelectMany(turn => turn.Approvals)
            .ToDictionary(request => request.RequestId, StringComparer.Ordinal);
        if (cards.Count == 0) return;

        var showing = new CancellationTokenSource();
        _showing = showing;
        try
        {
            if (await HeldAsync(chat.SessionId, showing.Token) is not { } held) return;
            var shown = held.Approvals.Where(state => cards.ContainsKey(state.RequestId));
            foreach (var state in shown) cards[state.RequestId].State = StateOf(state);
        }
        finally
        {
            // Done: let the source go, unless a stop already took it, which lets it go itself.
            if (Interlocked.CompareExchange(ref _showing, null, showing) == showing) showing.Dispose();
        }
    }

    /// <summary>Stops the asking, as the chat page goes away.</summary>
    public async ValueTask DisposeAsync() => await StopAskingAsync();

    /// <summary>
    /// Stops the asking going on now, if any, and lets its source go: cancelled first, so an asking still running
    /// sees it stopped before the source is gone.
    /// </summary>
    private async Task StopAskingAsync()
    {
        if (Interlocked.Exchange(ref _showing, null) is not { } asking) return;
        await asking.CancelAsync();
        asking.Dispose();
    }

    /// <summary>
    /// What the API holds of the chat's requests, asked again while a turn keeps it busy. None when the API let the
    /// chat go, the network failed, it stayed busy past two minutes, or a newer call stopped the asking.
    /// </summary>
    private async Task<ApprovalStatesReply?> HeldAsync(string sessionId, CancellationToken stop)
    {
        var giveUpAt = clock.GetUtcNow() + BusyBackoff.GiveUpAfter;
        var backoff = BusyBackoff.First;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var held = await approvals.StatesAsync(sessionId);
                return stop.IsCancellationRequested ? null : held;
            }
            catch (AgentApiException busy)
                when (busy.Status == HttpStatusCode.Conflict && clock.GetUtcNow() + backoff.Wait <= giveUpAt)
            {
                // A turn runs, so the API can't say yet: asked again below, once it may be done.
            }
            catch (Exception)
            {
                // A chat the API let go, a network that failed, or busy past the time: the cards stay as they are.
                return null;
            }

            if (!await WaitedAsync(backoff.Wait, stop)) return null;
            backoff = backoff.Next();
        }

        return null;
    }

    /// <summary>Waits on the chat's clock; false when a newer call stopped the asking first.</summary>
    private async Task<bool> WaitedAsync(TimeSpan wait, CancellationToken stop)
    {
        try
        {
            await Task.Delay(wait, clock, stop);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>The card's state for what the API holds of its request.</summary>
    /// <remarks>A switch on the stage and the outcome (ADR 0051), one arm a state.</remarks>
    private static ApprovalState StateOf(ApprovalRequestState held) => (held.Stage, held.Outcome) switch
    {
        (ApprovalStage.Waiting, _) => ApprovalState.Waiting,
        (_, ApprovalOutcome.Approved) => ApprovalState.Approved,
        (_, ApprovalOutcome.ApprovedForThisChat) => ApprovalState.ApprovedForThisChat,
        (_, ApprovalOutcome.WrittenOver) => ApprovalState.WrittenOver,
        _ => ApprovalState.Rejected
    };
}
