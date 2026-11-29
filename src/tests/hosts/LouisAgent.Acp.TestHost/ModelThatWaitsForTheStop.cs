using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.TestHost;

/// <summary>
/// A model that never answers: it waits until the stop cancels it, as a slow one would, takes a moment to unwind,
/// then ends with the cancellation. The test sees the prompt's cancelled reply only if the server waited for it.
/// </summary>
public sealed class ModelThatWaitsForTheStop : IChatClient
{
    /// <summary>How long it takes to unwind once cancelled, as a real model's client may.</summary>
    private static readonly TimeSpan Unwinding = TimeSpan.FromMilliseconds(300);

    /// <summary>Waits for the stop, then ends with it.</summary>
    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        await WaitForTheStopAsync(cancellationToken);
        throw new InvalidOperationException("never reached");
    }

    /// <summary>Streams nothing: waits for the stop, then ends with it.</summary>
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await WaitForTheStopAsync(cancellationToken);
        yield break;
    }

    /// <summary>Offers no services.</summary>
    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    /// <summary>Holds nothing to let go of.</summary>
    public void Dispose()
    {
    }

    /// <summary>Says on stderr that it was asked, waits for the cancellation, unwinds, then ends with it.</summary>
    private static async Task WaitForTheStopAsync(CancellationToken cancellationToken)
    {
        await Console.Error.WriteLineAsync(AskedLine);
        await Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default);
        await Task.Delay(Unwinding, CancellationToken.None);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>The line on stderr that says the prompt reached the model.</summary>
    public const string AskedLine = "#model-asked";
}
