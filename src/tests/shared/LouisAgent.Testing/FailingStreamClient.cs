using Microsoft.Extensions.AI;

namespace LouisAgent.Testing;

/// <summary>Streams one text update, then throws the given exception, as a provider does when a stream breaks.</summary>
/// <param name="exception">What the stream breaks with.</param>
/// <param name="speaksFirst">
/// Whether the words come before the failure; without them only the opening does, as when a busy provider refuses.
/// </param>
public sealed class FailingStreamClient(Exception exception, bool speaksFirst = true) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw exception;

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        yield return speaksFirst
            ? new ChatResponseUpdate(ChatRole.Assistant, "partial")
            : new ChatResponseUpdate { Role = ChatRole.Assistant };
        await Task.Yield();
        throw exception;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
