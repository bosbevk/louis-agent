using System.Runtime.CompilerServices;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Usage.Budgets;

/// <summary>
/// Asks the turn's budgets before every model request whether it may go. At a limit it sends nothing and ends the
/// turn with the budget reached; a warning lets the request go and waits on the turn's scope for the host to send.
/// A turn with no check, as in the CLI or Rider, is never stopped.
/// </summary>
/// <remarks>
/// Decorator, on Microsoft.Extensions.AI's own <see cref="DelegatingChatClient"/>, the shape its docs give for a client
/// that adds behaviour around another, as F8's <c>RetryingChatClient</c> is. It reads its check from the turn's
/// <see cref="UsageScope"/> (Louis's pick, F7.2), and sits inside the tool loop, so each round is checked before it is
/// sent. A budget is a best-effort limit (Louis's pick, FX268): the check reads what has been spent, and a request's
/// cost is counted only when it ends, so requests in flight together, several chats under a shared budget or a turn's
/// parallel tool calls, each pass it, and a budget may overshoot by what they cost together. A hard limit would
/// reserve each request's estimated cost before sending; that is planned, not built.
/// </remarks>
/// <param name="inner">The next client in the pipeline, toward the model.</param>
/// <seealso href="https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.delegatingchatclient">Microsoft: DelegatingChatClient</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
public sealed class BudgetCheckingChatClient(IChatClient inner) : DelegatingChatClient(inner)
{
    /// <summary>Asks the budgets, then the model if they let it.</summary>
    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        await CheckAsync(cancellationToken);
        return await base.GetResponseAsync(messages, options, cancellationToken);
    }

    /// <summary>Asks the budgets, then streams the model's answer if they let it.</summary>
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await CheckAsync(cancellationToken);
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
            yield return update;
    }

    /// <summary>
    /// Asks the turn's check, keeps its warnings on the turn, and throws at a limit, before anything is sent.
    /// </summary>
    private static async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (UsageScope.Current is not { Check: { } check } scope) return;

        var verdict = await check.BeforeAsync(scope, cancellationToken);
        foreach (var warning in verdict.Warnings) scope.Warn(warning);
        if (verdict.Stop is { } reached) throw new BudgetReachedException(reached);
    }
}
