using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Evals.Tests.Audit;

/// <summary>
/// The model an eval run's agent answers on in the audit coverage: told anything, it calls the desk's tool its test has
/// chosen, and once the call has come back it says it is done.
/// </summary>
/// <remarks>
/// Test double, on the shared <see cref="FakeChatClient"/>: each answer reads only the last message, so a run's every
/// turn calls the tool the test names at that moment, however many runs the host has played.
/// </remarks>
internal static class DeskCallingModel
{
    /// <summary>More answers than any one fixture's test asks for.</summary>
    private const int Answers = 64;

    /// <summary>A model that calls whichever tool the test names, each time a person speaks.</summary>
    public static FakeChatClient Create(Func<string> tool)
    {
        int calls = 0;
        return new FakeChatClient([
            .. Enumerable.Repeat<Func<IList<ChatMessage>, ChatResponse>>(messages =>
            {
                if (messages[^1].Role != ChatRole.User)
                    return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done."));

                var call = new FunctionCallContent($"desk-{Interlocked.Increment(ref calls)}", tool());
                return new ChatResponse(new ChatMessage(ChatRole.Assistant,
                    [new TextContent("Seeing to the desk."), call]));
            }, Answers)
        ]);
    }
}
